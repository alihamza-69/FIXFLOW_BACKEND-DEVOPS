# FixFlow — Intelligent Service Request & Resolution Management Platform

**FixFlow** is a unified, production-structured C# / .NET 10 platform built with **Clean Architecture**, **.NET MAUI Blazor Hybrid**, **Blazor WebAssembly PWA**, **ASP.NET Core Web API**, **EF Core (Npgsql for Supabase PostgreSQL)**, **local SQLite**, **SignalR**, **Microsoft Semantic Kernel + RAG**, **Docker**, and **xUnit**.

---

## 1. Problem Statement & Objectives

### Problem Statement
In universities, offices, and campuses, service and maintenance issues (IT hardware, electrical faults, Wi-Fi outages, plumbing/AC maintenance, cleaning, furniture repairs) are often reported informally via phone calls, chat messages, or word of mouth. This causes lost requests, unclear ownership, delayed resolution, and zero visibility into service performance.

### Objectives
- Centralize service request submission, assignment, progress remarks, and resolution tracking.
- Enforce role-based access control (RBAC) across **Requester**, **Administrator**, and **Technician (Staff)** roles.
- Deliver both a **Mobile App (.NET MAUI Blazor Hybrid)** and an **Installable Web Dashboard (Blazor PWA)** from one C# solution and one shared Razor UI library (`FixFlow.SharedUI`).
- Provide offline resilience via on-device **SQLite**, real-time updates via **SignalR**, fast reads via **Caching**, reliable async notifications via **`Channel<T>` + `BackgroundService`**, and intelligent grounded answers via **Microsoft Semantic Kernel + RAG**.

---

## 2. Scope & User Stories

### Scope
- **Mandatory v1 (Implemented):** JWT authentication & RBAC, 6 seeded categories (`IT Support`, `Electrical`, `Internet`, `Maintenance`, `Cleaning`, `Furniture`), 4 priorities (`Low`, `Medium`, `High`, `Critical`), 5-stage workflow (`Pending → Assigned → In Progress → Resolved → Closed`), admin & technician dashboards, filterable/searchable tables, live SignalR charts, local SQLite offline sync, `IMemoryCache` with invalidation, `Channel<T>` background retry queue, Semantic Kernel + RAG AI assistant, multi-stage Dockerfiles, xUnit automated suite, and DevOps CI/CD + Prometheus/cAdvisor/Grafana configs.

### User Stories
- **Requester:** Register/login, submit requests with category & priority, track status (`Pending` to `Closed`), view technician remarks & resolution details, work offline with SQLite, and ask the AI assistant.
- **Administrator:** Monitor all requests, view live KPI cards & SignalR charts, manage categories & user roles, and assign technicians.
- **Technician:** View assigned requests, move status to `In Progress`, post work remarks, record final resolution details, and mark `Resolved`.

---

## 3. Confirmed Technology Stack

| Layer | Technology |
|---|---|
| Language | C# (.NET 10) |
| Solution | Single Visual Studio solution (`FixFlow.sln`, 8 projects) |
| Mobile App | .NET MAUI Blazor Hybrid (Windows & Android) |
| Web Dashboard | Blazor WebAssembly Standalone PWA |
| Shared UI | Razor Class Library (`FixFlow.SharedUI`) |
| Backend API | ASP.NET Core Web API + Swagger/OpenAPI |
| Server Database | PostgreSQL hosted on Supabase (via EF Core + Npgsql + Migrations) |
| Local Offline DB | SQLite (`Microsoft.Data.Sqlite` on device) |
| Auth & Security | JWT Bearer + BCrypt password hashing + Role-based authorization |
| Real-Time | ASP.NET Core SignalR (`FixFlowHub`) |
| Caching | `IMemoryCache` (`MemoryCacheService` with prefix invalidation) |
| Background Queue | `System.Threading.Channels.Channel<T>` + `BackgroundService` |
| AI / RAG | Microsoft Semantic Kernel + Vector Cosine Similarity + RBAC Context |
| Containerization | Docker + Docker Compose |
| Automated Testing | xUnit + `WebApplicationFactory` |
| DevOps Layer | Git/GitHub, Jenkins (`Jenkinsfile`), Prometheus, cAdvisor, Grafana, GitOps (+ optional K8s/ArgoCD) |

---

## 4. Clean Architecture Structure

1. **`src/FixFlow.Domain`** — Pure domain entities (`User`, `Category`, `ServiceRequest`, `StaffAssignment`, `RequestUpdate`, `Notification`, `NotificationQueueItem`, `KnowledgeDocument`), enums, exceptions, and `RequestWorkflowRules`.
2. **`src/FixFlow.Application`** — DTOs, repository/service interfaces, `CacheKeys`, and application services (`AuthService`, `CategoryService`, `ServiceRequestService`, `UserService`, `DashboardService`, `NotificationService`).
3. **`src/FixFlow.Infrastructure`** — `FixFlowDbContext`, Npgsql migrations, `DbInitializer`, repositories, `BcryptPasswordHasher`, `JwtTokenGenerator`, `MemoryCacheService`, `ChannelBackgroundTaskQueue`, `NotificationQueueBackgroundService`, and `SemanticKernelRagService`.
4. **`src/FixFlow.API`** — REST controllers, `FixFlowHub` (SignalR), `GlobalExceptionMiddleware`, JWT Bearer config, `/health`, `/metrics`, Swagger UI.
5. **`src/FixFlow.SharedUI`** — Navy-blue & white SaaS CSS theme, `FixFlowMainLayout`, typed `FixFlowApiClient`, `FixFlowRealtimeClient`, `FixFlowAuthStateProvider`, and shared Razor pages/components.
6. **`src/FixFlow.Web`** — Thin Blazor WebAssembly PWA host (`manifest.webmanifest`, `service-worker.js`).
7. **`src/FixFlow.Mobile`** — .NET MAUI Blazor Hybrid host with `SqliteLocalOfflineStore`.
8. **`tests/FixFlow.Tests`** — xUnit domain, application, RAG isolation, and API integration tests.

> **Security Rule:** Neither `FixFlow.Web` nor `FixFlow.Mobile` contains any database connection strings or Supabase keys. All data access flows exclusively through authenticated `FixFlow.API` REST/SignalR endpoints.

---

## 5. System Diagrams

### Entity-Relationship (ER) Diagram
```mermaid
erDiagram
    USERS ||--o{ REQUESTS : "submits (user_id)"
    CATEGORIES ||--o{ REQUESTS : "classifies (category_id)"
    USERS ||--o{ REQUESTS : "assigned_to (assigned_technician_id)"
    REQUESTS ||--o{ STAFF_ASSIGNMENTS : "has"
    USERS ||--o{ STAFF_ASSIGNMENTS : "assigned (staff_id)"
    REQUESTS ||--o{ REQUEST_UPDATES : "tracks"
    USERS ||--o{ REQUEST_UPDATES : "authored_by (staff_id)"
    USERS ||--o{ NOTIFICATIONS : "receives"

    USERS {
        uuid id PK
        string name
        string email
        string password_hash
        string role
        boolean is_active
        timestamp created_at
    }
    CATEGORIES {
        uuid id PK
        string name
        string description
        boolean is_active
    }
    REQUESTS {
        uuid id PK
        uuid user_id FK
        uuid category_id FK
        uuid assigned_technician_id FK
        string title
        string description
        string priority
        string status
        string resolution_details
    }
    STAFF_ASSIGNMENTS {
        uuid id PK
        uuid request_id FK
        uuid staff_id FK
        uuid assigned_by_id FK
        timestamp assigned_at
    }
    REQUEST_UPDATES {
        uuid id PK
        uuid request_id FK
        uuid staff_id FK
        string status
        string remarks
        timestamp updated_at
    }
```

### Use Case Diagram
```mermaid
flowchart LR
    Requester((Requester))
    Admin((Administrator))
    Tech((Technician))

    UC1["Register & Login (JWT)"]
    UC2["Create & Track Service Requests"]
    UC3["View Offline Requests (SQLite)"]
    UC4["Ask AI Assistant (Semantic Kernel RAG)"]
    UC5["Manage Users & Categories"]
    UC6["Assign Technicians & Monitor Live Dashboard"]
    UC7["Update Progress, Add Remarks & Resolve"]
    UC8["Review & Close Request"]

    Requester --> UC1
    Requester --> UC2
    Requester --> UC3
    Requester --> UC4
    Requester --> UC8

    Admin --> UC1
    Admin --> UC4
    Admin --> UC5
    Admin --> UC6

    Tech --> UC1
    Tech --> UC4
    Tech --> UC7
```

### Request Workflow Diagram
```mermaid
flowchart LR
    Start([Start]) --> Login[Login / Register]
    Login --> Create[Requester Submits Request]
    Create --> Pending[Status: Pending]
    Pending --> Assign[Admin Assigns Technician]
    Assign --> Assigned[Status: Assigned]
    Assigned --> Work[Technician Starts Work + Remarks]
    Work --> InProg[Status: In Progress]
    InProg --> Resolve[Technician Resolves + Details]
    Resolve --> Resolved[Status: Resolved]
    Resolved --> Review[Requester Reviews Fix]
    Review --> Closed[Status: Closed]
    Closed --> End([End])
```

---

## 6. REST API Reference

| Method | Endpoint | Access | Purpose |
|---|---|---|---|
| `POST` | `/api/auth/register` | Public | Register a Requester account |
| `POST` | `/api/auth/login` | Public | Authenticate & issue JWT |
| `GET` | `/api/auth/me` | Authenticated | Current user profile |
| `GET` | `/api/categories` | Public | List active categories (cached) |
| `POST` / `PUT` | `/api/categories` | Administrator | Create / update category & invalidate cache |
| `GET` / `POST` | `/api/requests` | Authenticated | Role-scoped list / submit request |
| `GET` / `PUT` / `DELETE` | `/api/requests/{id}` | Owner / Admin / Assigned Tech | View details, edit/delete while Pending |
| `GET` / `POST` | `/api/requests/{id}/updates` | Authorized | View history / add remark or close |
| `GET` | `/api/admin/requests` | Administrator | Monitor all requests |
| `PUT` | `/api/admin/requests/{id}/assign` | Administrator | Assign technician |
| `PUT` | `/api/admin/requests/{id}/status` | Administrator | Update status |
| `GET` | `/api/staff/requests` (or `/api/technician/requests`) | Technician / Admin | View assigned requests |
| `PUT` | `/api/staff/requests/{id}/status` | Technician / Admin | Update progress & resolution |
| `GET` | `/api/users` & `/api/users/technicians` | Administrator | User & technician management |
| `GET` | `/api/dashboard/stats` | Authenticated | Cached KPI & chart stats |
| `GET` / `PUT` | `/api/notifications` | Authenticated | View / mark notifications read |
| `POST` | `/api/ai/ask` | Authenticated | Semantic Kernel + RAG Q&A |
| `POST` | `/api/ai/documents` | Administrator | Ingest custom RAG documents |
| `GET` | `/health` & `/metrics` | Public | Health check & Prometheus metrics |

---

## 7. How to Run Locally

### 1. Run the Backend API (with local SQLite dev DB or Supabase PostgreSQL)
```powershell
# Default local dev (uses fixflow_dev.db automatically)
dotnet run --project src/FixFlow.API/FixFlow.API.csproj --urls http://localhost:5080
```
To connect to **Supabase PostgreSQL**:
```powershell
$env:Database__Provider="PostgreSQL"
$env:Database__UseMigrations="true"
$env:ConnectionStrings__DefaultConnection="Host=db.<ref>.supabase.co;Port=5432;Database=postgres;Username=postgres;Password=<pwd>;SSL Mode=Require;Trust Server Certificate=true"
dotnet run --project src/FixFlow.API/FixFlow.API.csproj --urls http://localhost:5080
```
Swagger UI: `http://localhost:5080/swagger`

### 2. Run the Blazor WebAssembly PWA
```powershell
dotnet run --project src/FixFlow.Web/FixFlow.Web.csproj --urls http://localhost:5090
```
Open `http://localhost:5090` in Chrome/Edge and click **Install FixFlow** in the address bar to install the PWA.

### 3. Run the .NET MAUI Blazor Hybrid Mobile App (Windows)
```powershell
dotnet run --project src/FixFlow.Mobile/FixFlow.Mobile.csproj -f net10.0-windows10.0.19041.0
```
For Android emulator/device:
```powershell
dotnet build src/FixFlow.Mobile/FixFlow.Mobile.csproj -f net10.0-android
```

### 4. Seeded Demo Accounts
- **Administrator:** `admin@fixflow.edu.pk` / `Admin@123`
- **IT Technician:** `tech.it@fixflow.edu.pk` / `Tech@123`
- **Facilities Technician:** `tech.maint@fixflow.edu.pk` / `Tech@123`
- **Requester:** `requester@fixflow.edu.pk` / `User@123`

### 5. Run Automated xUnit Tests
```powershell
dotnet test tests/FixFlow.Tests/FixFlow.Tests.csproj --verbosity normal
```

### 6. Run with Docker & Monitoring (Prometheus + cAdvisor + Grafana)
```powershell
copy .env.example .env
# Edit .env with your Supabase PostgreSQL connection string & strong JWT secret
docker compose up -d --build
```
- API: `http://localhost:5080/swagger`
- Web PWA: `http://localhost:8085`
- cAdvisor: `http://localhost:8081`
- Prometheus: `http://localhost:9090`
- Grafana: `http://localhost:3000` (default `admin` / `admin`)
