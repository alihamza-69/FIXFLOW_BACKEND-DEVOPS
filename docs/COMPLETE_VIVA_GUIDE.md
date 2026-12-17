# FixFlow — Complete Viva Preparation & Demo Guide

**Course Context:** ADSCS-I-V (Instructor: Purwa Tariq), Full Stack Backend Lab, DevOps Lab — Air University Islamabad  
**Solution:** `FixFlow.sln` (8 C# / .NET 10 Projects)  
**Database:** PostgreSQL hosted on Supabase (EF Core + Npgsql + Migrations)

---

## 1. Your 60-Second Project Pitch (Memorize This Opening)

> "FixFlow is an intelligent service request and resolution management platform built 100% in C# and .NET 10 using Clean Architecture inside one Visual Studio solution. It replaces informal phone/WhatsApp maintenance reporting with a structured 5-stage workflow (`Pending → Assigned → In Progress → Resolved → Closed`) across three roles: Requester, Administrator, and Technician.
>
> Both our **.NET MAUI Blazor Hybrid mobile app** and our **Blazor WebAssembly PWA dashboard** reuse the exact same **FixFlow.SharedUI** Razor Class Library and communicate strictly over REST + JWT and SignalR with our **ASP.NET Core Web API**. Only the API connects to **Supabase PostgreSQL** via Entity Framework Core.
>
> On top of CRUD, we implemented all 10 mandatory enterprise features: typed HttpClient REST APIs, EF Core repositories with Npgsql migrations, local SQLite offline caching & sync, `IMemoryCache` with prefix invalidation, `Channel<T>` + `BackgroundService` retry queue, JWT RBAC auth, live SignalR dashboard updates, a **Microsoft Semantic Kernel + RAG AI Assistant**, multi-stage Docker containers, and passing xUnit unit + integration tests — plus Jenkins CI/CD, Prometheus/cAdvisor/Grafana monitoring with alerts, and GitOps."

---

## 2. Clean Architecture & Project Map (CLO-1)

Examiners love when you can draw or point to the dependency direction:

```text
FixFlow.Domain         (zero dependencies: entities, enums, RequestWorkflowRules)
       ▲
FixFlow.Application    (depends only on Domain: DTOs, interfaces, application services)
       ▲                  ▲
FixFlow.Infrastructure  FixFlow.SharedUI (Razor UI + FixFlowApiClient + FixFlowRealtimeClient)
       ▲                  ▲         ▲
FixFlow.API          FixFlow.Web   FixFlow.Mobile
(REST + JWT +        (Blazor PWA)  (MAUI + SQLite offline)
 SignalR Hub)
```

| Project | Exact Role | Key Files to Mention in Viva |
|---|---|---|
| `FixFlow.Domain` | Entities, enums, workflow state machine | `RequestWorkflowRules.cs`, `ServiceRequest.cs` |
| `FixFlow.Application` | Use cases, DTOs, repository/service interfaces | `ServiceRequestService.cs`, `AuthService.cs`, `DashboardService.cs` |
| `FixFlow.Infrastructure` | EF Core Npgsql, Cache, Queue, AI RAG, Security | `FixFlowDbContext.cs`, `MemoryCacheService.cs`, `NotificationQueueBackgroundService.cs`, `SemanticKernelRagService.cs` |
| `FixFlow.API` | REST controllers, SignalR hub, JWT, `/health`, `/metrics` | `Program.cs`, `FixFlowHub.cs`, `GlobalExceptionMiddleware.cs` |
| `FixFlow.SharedUI` | Shared Navy & White UI components + typed API client | `FixFlowApiClient.cs`, `DashboardPage.razor`, `AiAssistantPage.razor` |
| `FixFlow.Web` | Installable Blazor WebAssembly PWA | `Program.cs`, `manifest.webmanifest`, `service-worker.js` |
| `FixFlow.Mobile` | .NET MAUI Blazor Hybrid (Android/Windows) | `MauiProgram.cs`, `SqliteLocalOfflineStore.cs` |
| `FixFlow.Tests` | xUnit Domain, Application, Queue, Offline & API tests | `DomainTests.cs`, `ApplicationServiceTests.cs`, `ApiIntegrationTests.cs`, `ClientAndQueueTests.cs` |

---

## 3. All 10 Mandatory Enterprise Features (CLO-1 & CLO-2)

1. **REST APIs:** `RequestsController`, `AuthController`, `CategoriesController`, `AdminAndUsersController`, `StaffController`, `DashboardNotificationsAiController`, consumed via typed `IFixFlowApiClient` (`FixFlowApiClient`).
2. **Data Access (EF Core + Npgsql + Repositories):** Repository interfaces in `FixFlow.Application/Interfaces/IRepositories.cs`, implemented in `Repositories.cs`, mapped in `FixFlowDbContext.cs` with `InitialCreate` migration applied to Supabase PostgreSQL.
   - *Why EF Core over raw ADO.NET?* Strong typing, LINQ eager loading (`Include`), automatic Npgsql schema migrations, and easier testability with SQLite in-memory/file providers while still isolating queries behind repository interfaces.
3. **Local SQLite (Mobile Offline):** `SqliteLocalOfflineStore` stores `cached_categories`, `cached_requests`, `cached_request_details`, and `pending_offline_requests`. Only actual connectivity errors (`HttpRequestException` with `StatusCode == null`) trigger offline fallback; `401` clears the session cleanly.
4. **Cache Strategy:** `MemoryCacheService` wraps `IMemoryCache`.
   - Caches `Categories` (15 min TTL) and role-scoped `DashboardStatsDto` (2 min TTL).
   - Invalidates `Categories` + `dashboard:stats:*` when categories change, and invalidates `dashboard:stats:*` whenever any request is created, assigned, updated, or deleted.
5. **Background Queue:** Bounded `Channel<BackgroundJobWorkItem>` (`ChannelBackgroundTaskQueue`) consumed by `NotificationQueueBackgroundService` (`BackgroundService`), persisting `NotificationQueueItem` audit rows and retrying failed deliveries up to 3 times with backoff before pushing via SignalR.
6. **Authentication & Security:** BCrypt password hashing (`workFactor: 11`), JWT Bearer tokens (`Issuer`, `Audience`, `Lifetime`, `SigningKey`), `[Authorize(Roles = ...)]`, self-registration locked to `UserRole.Requester`, and **zero database credentials in Mobile/Web**.
7. **Real-Time Updates (SignalR):** `FixFlowHub` at `/hubs/fixflow` assigns authenticated users to `user:{id}` and `role:{role}` groups and broadcasts `RequestCreated`, `RequestAssigned`, `RequestUpdated`, and `NotificationReceived` to update dashboards and charts live.
8. **AI Component (Semantic Kernel + RAG):** `SemanticKernelRagService` chunks documentation (`ChunkText`, 90 words + 15 overlap), generates 256-dim embeddings, ranks chunks + **role-filtered live requests** via cosine similarity, and runs Semantic Kernel `IChatCompletionService` (or deterministic grounded RAG fallback if no LLM API key is set).
9. **Containerization (Docker):** Multi-stage `Dockerfile` (API on port `8080` with `/health` check) and `Dockerfile.web` (Nginx serving Blazor PWA), orchestrated via `docker-compose.yml`.
10. **Automated Tests (xUnit):** `DomainTests`, `ApplicationServiceTests`, `ClientAndQueueTests`, and `ApiIntegrationTests` (using `WebApplicationFactory<Program>`).

---

## 4. Top 20 Viva Questions & Crisp Answers

### Architecture & C# Stack
1. **Q: Why did you put `RequestWorkflowRules` in `FixFlow.Domain` instead of the UI or Controller?**  
   *A:* Domain rules belong in the innermost layer so they are enforced uniformly whether requests come from Mobile, Web, Swagger, or unit tests—never duplicated in UI code.
2. **Q: How do Mobile and Web share screens?**  
   *A:* All Razor pages (`LoginPage`, `DashboardPage`, `RequestsPage`, `RequestDetailPage`, `ManagePage`, `NotificationsPage`, `AiAssistantPage`) and CSS (`fixflow.css`) live in `FixFlow.SharedUI`. `FixFlow.Web` and `FixFlow.Mobile` only configure platform DI (`MauiProgram.cs` vs `Program.cs`) and host `<FixFlow.SharedUI.Routes />`.
3. **Q: Why do Mobile and Web NOT connect directly to Supabase PostgreSQL?**  
   *A:* Exposing a database connection string or Supabase service-role key inside a client app lets anyone extract it and bypass row-level/role rules. Only `FixFlow.API` talks to Supabase; clients only send JWTs over HTTP/SignalR.

### Data, Caching & Queue
4. **Q: Why did you choose EF Core (Npgsql) behind repository interfaces?**  
   *A:* Repository interfaces decouple `Application` services from EF Core, and EF Core gives us type-safe migrations (`dotnet ef migrations add InitialCreate`), navigation loading, and easy SQLite testing.
5. **Q: What do you cache, for how long, and when do you invalidate?**  
   *A:* Categories (15m TTL) because they rarely change, and Dashboard Stats (2m TTL) because aggregations are expensive. Mutations explicitly call `Remove` / `RemoveByPrefix("dashboard:stats:")` so users never see stale numbers.
6. **Q: Why use `Channel<T>` + `BackgroundService` instead of sending notifications inline in the HTTP controller?**  
   *A:* Inline notification/retry logic slows down HTTP responses and fails if a transient error occurs. Writing to `Channel<T>` returns immediately and `NotificationQueueBackgroundService` persists, retries (up to 3 times), and pushes via SignalR asynchronously.

### Real-Time, Offline & AI
7. **Q: How does SignalR know which users should receive a live update?**  
   *A:* When a client connects to `/hubs/fixflow` with a JWT (`access_token`), `FixFlowHub.OnConnectedAsync` adds them to `user:{userId}` and `role:{role}` groups. Creating a request notifies `role:Administrator`; assigning notifies the assigned technician and requester.
8. **Q: How does offline mode work in MAUI Mobile?**  
   *A:* Whenever `GetCategoriesAsync`, `GetRequestsAsync`, or `GetRequestDetailAsync` succeeds online, `SqliteLocalOfflineStore` caches the JSON in `fixflow_offline.db`. If a network failure occurs (`HttpRequestException` with `StatusCode == null`), it reads from SQLite and queues newly created requests in `pending_offline_requests` until **Sync** is clicked.
9. **Q: How do you prevent HTTP 401 from being confused with offline mode?**  
   *A:* In `FixFlowApiClient`, `EnsureSuccessAsync` inspects `HttpStatusCode.Unauthorized`, clears the invalid session, and throws an auth error. Only network errors without an HTTP status code trigger SQLite fallback.
10. **Q: Explain how your Semantic Kernel + RAG AI works and how it protects user privacy.**  
    *A:* First we ingest & chunk FixFlow docs into `knowledge_documents` with vector embeddings. When a user asks a question, we embed the query, retrieve top-K chunks via cosine similarity, **AND filter live `ServiceRequest` records strictly by the caller's role** (a Requester only sees their own requests; a Technician only sees assigned ones). Then Semantic Kernel synthesizes a grounded answer with citations.

### DevOps Lab Questions
11. **Q: What happens in your `Jenkinsfile` pipeline?**  
    *A:* Checkout → `dotnet restore` & `Release` build → `dotnet test` (xUnit) → Secret scan (blocks hardcoded `service_role`/keys) → Docker image build (`Dockerfile`, `Dockerfile.web`) → `docker compose up -d` → `/health` smoke check.
12. **Q: How does monitoring work?**  
    *A:* `cAdvisor` collects container CPU, memory, and status metrics; `FixFlow.API` exposes `/metrics` (`fixflow_up`, `fixflow_requests_total`, `fixflow_users_total`); `Prometheus` scrapes both every 15s and evaluates alert rules (`FixFlowApiDown`, `HighContainerCpuUsage`); `Grafana` visualizes everything via provisioned dashboard `fixflow-dashboard.json`.
13. **Q: How do you perform a GitOps deployment update and rollback?**  
    *A:* We bump the image tag in `devops/gitops/docker-compose.gitops.yml`, commit & push to GitHub, and run `docker compose -f devops/gitops/docker-compose.gitops.yml up -d`. To roll back, we run `git revert HEAD` and re-apply Docker Compose (or ArgoCD sync if using the optional `devops/k8s` + `devops/argocd` manifests).
14. **Q: What conflicts existed between the 3 project documents?**  
    *A:* (1) Proposal listed mobile/AI/analytics as Future Scope, whereas the Semester Guideline made them mandatory → implemented all in v1. (2) DevOps Lab asked for a DB container in Compose while Semester Guideline required hosted Supabase PostgreSQL → primary API connects to Supabase via `.env`, and `docker-compose.devops.yml` provides a local PostgreSQL container profile for isolated DevOps demos. (3) Team size: 3 in Proposal vs 1–2 in Semester/DevOps guidelines (flagged for instructor confirmation).

---

## 5. Exact 5-Minute Live Viva Demo Script

1. **Show Solution & Architecture (30s):** Open `FixFlow.sln` (8 projects) and show `RequestWorkflowRules.cs` + `FixFlowApiClient.cs` (no DB secrets in `Web` or `Mobile`).
2. **Show Automated Tests Passing (30s):**
   ```powershell
   dotnet test tests/FixFlow.Tests/FixFlow.Tests.csproj --verbosity normal
   ```
3. **Show Live Web PWA + SignalR Real-Time (90s):**
   - Open `http://localhost:5090` (Chrome/Edge) in **Window A** as **Admin** (`admin@fixflow.edu.pk` / `Admin@123`).
   - Open **Window B** (Incognito) as **Requester** (`requester@fixflow.edu.pk` / `User@123`).
   - Submit a new request in Window B → watch it appear live on the Admin dashboard & chart in Window A via SignalR!
   - Assign it to `Ammar Ishfaq (IT Tech)` in Window A → open `tech.it@fixflow.edu.pk` (`Tech@123`), mark `In Progress` with a remark, then `Resolved`, then close as Requester.
4. **Show Semantic Kernel + RAG AI (45s):**
   - Open **AI Assistant (RAG)** page, click `"How do I submit a maintenance request?"`, show the grounded answer + citation scores.
   - Ask about another user's private ticket as Requester to prove RBAC isolation.
5. **Show MAUI Mobile + SQLite Offline Sync (45s):**
   - Run `dotnet run --project src/FixFlow.Mobile/FixFlow.Mobile.csproj -f net10.0-windows10.0.19041.0` (or Android).
   - Sign in, load requests, stop the API briefly to show offline SQLite read + offline request queuing, restart API, and tap **Sync**.
6. **Show Docker + Monitoring + GitOps (60s):**
   - Run `docker compose up -d --build` (with Docker Desktop running).
   - Open Grafana (`http://localhost:3000`), Prometheus (`http://localhost:9090/alerts`), cAdvisor (`http://localhost:8081`), and `Jenkinsfile`.
