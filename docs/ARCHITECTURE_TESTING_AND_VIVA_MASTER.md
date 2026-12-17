# FixFlow — Complete Architecture, Testing & Viva Master Handbook

This handbook combines the **full system architecture**, **every testing method (automated + manual + DevOps)**, and **complete Viva preparation** (ADSCS-I-V + Full Stack Backend Lab + DevOps Lab) into one reference.

---

## PART 1: COMPLETE PROJECT ARCHITECTURE

### 1.1 High-Level System Architecture (Clients → API → Supabase & Enterprise Services)

```mermaid
flowchart TB
    subgraph Clients["Client Layer (Zero DB Secrets)"]
        Web["FixFlow.Web\n(Blazor WASM Standalone PWA)\nhttp://localhost:5090 / :8085"]
        Mobile["FixFlow.Mobile\n(.NET MAUI Blazor Hybrid)\nWindows & Android"]
        LocalDB[("On-Device SQLite\nfixflow_offline.db\n4 offline tables")]
        SharedUI["FixFlow.SharedUI\n(Shared Razor Class Library)\nPages, Components, FixFlowApiClient,\nFixFlowRealtimeClient, SessionState"]
        Web --> SharedUI
        Mobile --> SharedUI
        Mobile <--> LocalDB
    end

    subgraph ApiHost["ASP.NET Core Web API (FixFlow.API — Port 5080 / 8080)"]
        Middleware["GlobalExceptionMiddleware + JWT Bearer + CORS"]
        Controllers["REST Controllers\nAuth, Categories, Requests, Admin, Users, Staff, Dashboard, Notifications, Ai"]
        Hub["FixFlowHub (/hubs/fixflow)\nSignalR Groups: user:{id}, role:{role}"]
        Metrics["/health & /metrics (Prometheus)"]
    end

    subgraph AppCore["Clean Architecture Core"]
        Application["FixFlow.Application\nServices, DTOs, Interfaces, CacheKeys"]
        Domain["FixFlow.Domain\nEntities, Enums, RequestWorkflowRules, DomainExceptions"]
        Application --> Domain
    end

    subgraph Infra["FixFlow.Infrastructure"]
        EFCore["FixFlowDbContext (EF Core + Npgsql)\nRepositories + DbInitializer"]
        Cache["MemoryCacheService\n(IMemoryCache + Prefix Invalidation)"]
        Queue["ChannelBackgroundTaskQueue\n+ NotificationQueueBackgroundService"]
        RAG["SemanticKernelRagService\n(Chunking + 256d Embeddings + Cosine + SK)"]
        Security["BcryptPasswordHasher + JwtTokenGenerator"]
    end

    DB[("Supabase PostgreSQL\n8 Tables via SSL\n(Only API connects here)")]

    SharedUI -- "REST + JWT Bearer" --> Middleware
    SharedUI <-- "WebSockets / SignalR" --> Hub
    Middleware --> Controllers
    Controllers --> Application
    Controllers --> Hub
    Infra -.implements.-> Application
    EFCore -- "Npgsql SSL" --> DB
```

### 1.2 Clean Architecture Dependency Rule (8 Projects in `FixFlow.sln`)

| # | Project | Depends On | Exact Responsibility | Key Classes / Files |
|---|---|---|---|---|
| 1 | `FixFlow.Domain` | *(None)* | Core entities, enums, exceptions, workflow rules | `User`, `Category`, `ServiceRequest`, `StaffAssignment`, `RequestUpdate`, `Notification`, `NotificationQueueItem`, `KnowledgeDocument`, `RequestWorkflowRules` |
| 2 | `FixFlow.Application` | `Domain` | DTOs, repository & service contracts, business use cases | `AuthService`, `CategoryService`, `UserService`, `ServiceRequestService`, `DashboardService`, `NotificationService`, `CacheKeys` |
| 3 | `FixFlow.Infrastructure` | `Domain`, `Application` | EF Core PostgreSQL/SQLite, Caching, `Channel<T>` Queue, Security, Semantic Kernel RAG | `FixFlowDbContext`, `DbInitializer`, `Repositories.cs`, `MemoryCacheService`, `NotificationQueueBackgroundService`, `SemanticKernelRagService`, `BcryptPasswordHasher`, `JwtTokenGenerator` |
| 4 | `FixFlow.API` | `Application`, `Infrastructure` | HTTP endpoints, JWT auth, SignalR hub, Swagger, error middleware, metrics | `Program.cs`, `FixFlowHub`, `GlobalExceptionMiddleware`, 9 Controllers |
| 5 | `FixFlow.SharedUI` | `Domain`, `Application` | Reusable Razor UI, Navy/White CSS, typed API client, SignalR client, auth state | `FixFlowApiClient`, `FixFlowRealtimeClient`, `FixFlowSessionState`, `FixFlowAuthStateProvider`, `DashboardPage`, `RequestsPage`, `RequestDetailPage`, `ManagePage`, `NotificationsPage`, `AiAssistantPage`, `LoginPage` |
| 6 | `FixFlow.Web` | `SharedUI`, `Application`, `Domain` | Blazor WebAssembly Standalone PWA host (`manifest.webmanifest`, `service-worker.js`) | `Program.cs`, `App.razor`, `wwwroot/appsettings.json` |
| 7 | `FixFlow.Mobile` | `SharedUI`, `Application`, `Domain` | .NET MAUI Blazor Hybrid host (`net10.0-windows10.0.19041.0` & `net10.0-android`) + SQLite offline store | `MauiProgram.cs`, `SqliteLocalOfflineStore.cs`, `App.xaml.cs` |
| 8 | `FixFlow.Tests` | `Domain`, `Application`, `Infrastructure`, `API`, `SharedUI` | Automated xUnit unit, queue, offline-client, and API integration tests | `DomainTests`, `ApplicationServiceTests`, `ClientAndQueueTests`, `ApiIntegrationTests` |

### 1.3 Request Lifecycle & Data Flow (End-to-End)

1. **Authentication:** Client posts credentials to `POST /api/auth/login` → `AuthService` verifies BCrypt hash → `JwtTokenGenerator` signs HMAC-SHA256 JWT containing `sub`, `NameIdentifier`, `Email`, `Name`, `Role` → Client stores token in `FixFlowSessionState` and connects SignalR to `/hubs/fixflow?access_token=...`.
2. **Request Creation:** Requester submits form in `RequestsPage` → `FixFlowApiClient.CreateRequestAsync` sends `POST /api/requests` with JWT → `ServiceRequestService.CreateAsync` saves `ServiceRequest` (`Pending`) + initial `RequestUpdate` in PostgreSQL → invalidates `dashboard:stats:*` cache → broadcasts `RequestCreated` via SignalR to `role:Administrator` & requester → enqueues `BackgroundJobWorkItem` into bounded `Channel<T>` → `NotificationQueueBackgroundService` persists `NotificationQueueItem` + `Notification` (with up to 3 retries) and pushes `NotificationReceived` via SignalR.
3. **Workflow State Machine (`RequestWorkflowRules`):**
   - `Pending → Assigned` (Administrator only via `PUT /api/admin/requests/{id}/assign`)
   - `Assigned → InProgress` (Technician/Admin via `PUT /api/staff/requests/{id}/status`)
   - `InProgress → Resolved` (Technician/Admin with `ResolutionDetails`)
   - `Resolved → Closed` (Requester via `POST /api/requests/{id}/updates` or Admin via status update)
   - Technicians **cannot** update requests not assigned to them (`ForbiddenException` → `403`).
   - Requesters **cannot** assign, start, or resolve requests (`403`).
4. **Offline Mode (MAUI Mobile):**
   - On successful online reads, `FixFlowApiClient` saves `categories`, `requests`, and `request_details` into `fixflow_offline.db` (`SqliteLocalOfflineStore`).
   - On network failure (`HttpRequestException` where `StatusCode is null`), `FixFlowApiClient` reads cached records from SQLite and queues newly created requests into `pending_offline_requests`.
   - On HTTP `401 Unauthorized`, `FixFlowApiClient` **clears the session** and surfaces an auth error (never masks `401` as offline).
5. **Semantic Kernel + RAG Pipeline (`SemanticKernelRagService`):**
   - Seed docs (4 SOP/guide docs) are split by `ChunkText` (90 words, 15 overlap), embedded into 256-dim normalized vectors, and saved in `knowledge_documents`.
   - On `POST /api/ai/ask`, the question is embedded, matched by cosine similarity against `knowledge_documents` (role-filtered) **plus** live `Categories` **plus** live `ServiceRequests` filtered strictly by the caller's `UserRole` & `UserId`.
   - If `AI:ApiKey` is configured, Semantic Kernel `IChatCompletionService` generates the answer; otherwise deterministic grounded RAG synthesis formats the top retrieved chunks + citations.

### 1.4 DevOps & Monitoring Architecture

```text
Developer Push / PR ─▶ GitHub ─▶ Jenkins (Jenkinsfile)
                                   ├── 1. Checkout
                                   ├── 2. dotnet restore & Release build (API + Web)
                                   ├── 3. dotnet test (14/14 xUnit)
                                   ├── 4. Secret scan (blocks service_role / keys)
                                   ├── 5. docker build (Dockerfile + Dockerfile.web)
                                   ├── 6. docker compose up -d
                                   └── 7. Smoke check GET /health

Running Stack (fixflow-net bridge network):
  fixflow-api (:5080 -> :8080) ──▶ Supabase PostgreSQL (via .env)
  fixflow-web (:8085 -> :80)   ──▶ Browser calls API :5080
  cadvisor    (:8081 -> :8080) ──▶ Container CPU/Memory/Status metrics
  prometheus  (:9090)          ──▶ Scrapes fixflow-api:8080/metrics & cadvisor:8080
                                   Evaluates alerts.yml (FixFlowApiDown, HighContainerCpuUsage)
  grafana     (:3000)          ──▶ Visualizes fixflow-dashboard.json
```

---

## PART 2: COMPLETE STEP-BY-STEP TESTING GUIDE

### 2.1 Automated xUnit Tests (14/14 Tests)
Run from `c:\Users\Numan\Desktop\FIXFLOW`:
```powershell
dotnet test tests/FixFlow.Tests/FixFlow.Tests.csproj --verbosity normal
```
What is verified:
- `DomainTests` (4 tests): Happy path `Pending → Assigned → InProgress → Resolved → Closed`, invalid jump rejection (`400`), Requester role blocks, Technician close block.
- `ApplicationServiceTests` (4 tests): Register forces `Requester` & rejects duplicate email, Category cache population & invalidation, Request creation enqueues background + SignalR events, RAG AI enforces Requester data isolation (Alice cannot retrieve Bob's secret request).
- `ClientAndQueueTests` (3 tests): `FixFlowApiClient` clears session on `401`, falls back to `ILocalOfflineStore` on network error, `ChannelBackgroundTaskQueue` + `NotificationQueueBackgroundService` persists `Notification` + `Completed` queue audit.
- `ApiIntegrationTests` (3 tests): `/health`, `/metrics`, `/api/categories` return `200`; `/api/requests` without JWT returns `401` with `"Authentication required"`; full end-to-end HTTP lifecycle (`Register → Create Request → 403 RBAC check → Admin Assign → Tech InProgress/Resolved → Requester Close → RAG AI Ask`).

### 2.2 API & Swagger Manual Testing (`http://localhost:5080/swagger`)
1. Open `http://localhost:5080/swagger`.
2. Expand `POST /api/auth/login`, click **Try it out**, enter:
   `{"email":"admin@fixflow.edu.pk","password":"Admin@123"}` → **Execute**.
3. Copy the `token` string from the response.
4. Click the green **Authorize** button at the top-right of Swagger, paste ONLY the token (without `Bearer `), click **Authorize**, then **Close**.
5. Test protected endpoints: `GET /api/requests`, `GET /api/dashboard/stats`, `POST /api/ai/ask`.

### 2.3 Web PWA + Real-Time SignalR Testing (`http://localhost:5090`)
1. **Window A (Normal Chrome/Edge):** Go to `http://localhost:5090`, click **Admin** demo button (`admin@fixflow.edu.pk` / `Admin@123`) → Sign In. Confirm top-right shows green **SignalR Live** badge.
2. **Window B (Incognito Window):** Go to `http://localhost:5090`, click **Requester** demo button (`requester@fixflow.edu.pk` / `User@123`) → Sign In.
3. **Live Event Test:** In Window B, open **My Requests** → **+ Submit New Request** → submit a Critical IT Support ticket. Watch Window A's Dashboard automatically show the live notification banner, incremented summary card, and updated bar chart without refreshing!
4. **Full Workflow Test:**
   - Window A (Admin): Open the new request → **Administrator Assignment** → select `Ammar Ishfaq (IT Tech)` → **Assign Technician**.
   - Window B (or 3rd profile): Sign in as `tech.it@fixflow.edu.pk` / `Tech@123` → Open the assigned request → set **In Progress** + remark → set **Resolved** + resolution details.
   - Sign in back as Requester → open the request → click **Confirm & Close Request**.
5. **PWA Install Test:** In Chrome/Edge address bar on `http://localhost:5090`, click the **Install** icon to install FixFlow as a standalone desktop/browser app.

### 2.4 MAUI Mobile App + SQLite Offline Sync Testing
1. Start API (`http://localhost:5080`) first, then run Windows MAUI app:
   ```powershell
   dotnet run --project src/FixFlow.Mobile/FixFlow.Mobile.csproj -f net10.0-windows10.0.19041.0
   ```
2. Sign in as `requester@fixflow.edu.pk` / `User@123` and open **Dashboard** & one request detail (this populates `fixflow_offline.db` in `FileSystem.AppDataDirectory`).
3. Temporarily stop the API (`Ctrl+C` or kill daemon), navigate/reload requests in MAUI → **Offline SQLite Cache** badge appears and cached requests/details still open!
4. Submit a new request while API is stopped → it queues in `pending_offline_requests`.
5. Restart the API, click **Sync Offline Request(s)** on Dashboard → queued request uploads to Supabase PostgreSQL!

### 2.5 Docker & Monitoring Stack Testing (Requires Docker Desktop Running)
```powershell
docker compose up -d --build
```
- Verify containers: `docker compose ps` (5 containers: `fixflow-api`, `fixflow-web`, `fixflow-cadvisor`, `fixflow-prometheus`, `fixflow-grafana`).
- Check Prometheus targets & alerts: `http://localhost:9090/targets` and `http://localhost:9090/alerts` (both `fixflow-api` and `cadvisor` should be `UP`).
- Check Grafana: `http://localhost:3000` (`admin` / `admin`) → Dashboards → **FixFlow** → **FixFlow Container & API Monitoring** (shows API Status, Active Containers, CPU, Memory, Container Status table).
- **Alert Test:** Stop `fixflow-api` (`docker stop fixflow-api`) for 30s → check `http://localhost:9090/alerts` to see `FixFlowApiDown` change to `FIRING`, then `docker start fixflow-api`.

### 2.6 GitOps Update & Rollback Testing
```powershell
# 1. Bump version in devops/gitops/docker-compose.gitops.yml and commit
# 2. Deploy:
docker compose -f devops/gitops/docker-compose.gitops.yml up -d
# 3. Rollback via Git:
git revert HEAD --no-edit
docker compose -f devops/gitops/docker-compose.gitops.yml up -d
```

---

## PART 3: COMPLETE VIVA PREPARATION (EVERY DETAIL)

### 3.1 Seeded Demo Credentials Cheat Sheet
- **Administrator:** `admin@fixflow.edu.pk` / `Admin@123` (`Ali Hamza (Admin)`)
- **IT Technician:** `tech.it@fixflow.edu.pk` / `Tech@123` (`Ammar Ishfaq (IT Tech)`)
- **Facilities Technician:** `tech.maint@fixflow.edu.pk` / `Tech@123` (`Abu Hurairah (Facilities Tech)`)
- **Requester:** `requester@fixflow.edu.pk` / `User@123` (`Ayesha Khan (Student)`)

### 3.2 Key Technical Decisions Examiners Ask About
1. **Why EF Core + Npgsql behind Repository Interfaces?**
   - Interfaces (`IServiceRequestRepository`, etc.) live in `FixFlow.Application`, keeping business logic independent of EF Core. EF Core gives type-safe LINQ queries, eager loading (`Include`), and versioned schema migrations (`InitialCreate`) for Supabase PostgreSQL, while allowing SQLite in-memory tests in `FixFlow.Tests`.
2. **Why `System.Threading.Channels.Channel<T>` instead of `Task.Run`?**
   - `Channel.CreateBounded(500)` provides thread-safe backpressure, single-reader async enumeration inside `NotificationQueueBackgroundService` (`BackgroundService`), graceful shutdown via `CancellationToken`, persistent `NotificationQueueItem` audit logs, and 3 automatic retries on transient errors.
3. **Why does RAG store `embedding_json` in `knowledge_documents`?**
   - Free/shared hosted PostgreSQL instances may not have the `pgvector` extension enabled. Storing normalized 256-dim float vectors as JSON and computing cosine similarity in `SemanticKernelRagService` guarantees zero-extension portability on Supabase while demonstrating true chunking + vector retrieval + Semantic Kernel synthesis + RBAC filtering.
4. **How is security guaranteed across Mobile, Web, and API?**
   - Zero DB connection strings or Supabase secrets in `FixFlow.Web` or `FixFlow.Mobile`.
   - Passwords hashed with BCrypt (`workFactor: 11`).
   - Public registration (`POST /api/auth/register`) hardcodes `UserRole.Requester` to block privilege escalation.
   - Every controller enforces `[Authorize]` + `[Authorize(Roles = ...)]`, and `ServiceRequestService` verifies ownership/assignment per request.
5. **How were conflicts across the 3 project PDFs resolved?**
   - Semester Project Guideline is authoritative for the stack (100% C#, .NET 10, MAUI Blazor Hybrid, Blazor PWA, ASP.NET Core API, Supabase PostgreSQL, Semantic Kernel RAG).
   - Proposal's "Future Scope" items (mobile, push notifications, analytics, AI) were promoted to v1 mandatory features.
   - DevOps Lab's containerized DB & ArgoCD requirements are supported cleanly via optional `docker-compose.devops.yml` and `devops/k8s/` + `devops/argocd/` without breaking the primary Supabase + Docker deployment.
   - Proposal's 3-member group vs Semester/DevOps 1–2 member limit is explicitly documented for instructor confirmation.
