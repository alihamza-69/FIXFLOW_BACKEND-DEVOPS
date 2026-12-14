# FixFlow — Phase 1: Requirements Analysis, Conflict Resolution & Architecture

**Project:** FixFlow — Intelligent Service Request & Resolution Management Platform  
**Course Context:** ADSCS-I-V (Semester Project Guideline), Full Stack Backend Lab, DevOps Lab — Air University Islamabad  
**Authoritative Tech Stack Source:** Semester Project Guideline (ADSCS-I-V, Instructor: Purwa Tariq)  
**Target Completion Deadline:** December 18, 2026 (Schedule: Dec 14 – Dec 18, 2026)

---

## 1. Document Sources Analyzed

1. **FixFlow Full Stack Backend Lab Proposal** (`FixFlow_Project_Proposal.pdf`) — Defines the FixFlow domain, 3 user roles (Requester, Administrator, Staff/Technician), 5 core database tables, 7-step workflow, categories, priorities, REST endpoints, and layered design.
2. **Semester Project Guideline (ADSCS-I-V)** (`Semester_Project_Guideline.pdf`) — Authoritative stack mandate: 100% C# in one Visual Studio solution, `.NET MAUI Blazor Hybrid` + `Blazor Web PWA` sharing a Razor Class Library (`SharedUI`), `ASP.NET Core Web API`, `PostgreSQL on Supabase` via `EF Core (Npgsql)`, local `SQLite`, `JWT` auth, `Caching`, `Channel<T>`/`BackgroundService`, `SignalR`, `Microsoft Semantic Kernel + RAG`, `Docker`, `xUnit`, real-user testing (≥5 users), and viva evidence.
3. **DevOps Lab Project Description** (`DevOps_Lab_Project_Description.pdf`) — Adds Git/GitHub branching & PR/merge-conflict workflow, `Jenkinsfile` CI/CD with GitHub webhook and security check, `Docker` + `Docker Compose`, `cAdvisor` + `Prometheus` + `Grafana` monitoring with alerts, and GitOps (Docker Compose + optional ArgoCD).

---

## 2. Conflict Analysis & Resolution Log

| # | Conflict Area | Proposal / DevOps Doc | Semester Guideline (Authoritative) | Resolution & Instructor Clarification Note |
|---|---|---|---|---|
| 1 | **Future vs. Mandatory Features** | Backend Proposal lists mobile app, notifications, analytics, and AI under *Future Scope*. | Mobile app (MAUI Blazor Hybrid), SignalR real-time updates, dashboard charts, and Semantic Kernel + RAG AI are **mandatory**. | **Semester Guideline prioritized.** All 10 enterprise features are implemented in v1. |
| 2 | **Database Hosting (Supabase vs. Container)** | DevOps Lab Task 3/7 requires running the database in a Docker container connected via Docker Compose networking. | Requires **PostgreSQL hosted on Supabase**, accessed only by the API. | **Primary API Dockerfile** connects securely to hosted **Supabase PostgreSQL** via environment variables. An optional `docker-compose.devops.yml` profile includes a PostgreSQL container for isolated DevOps/CI lab demonstrations. *(Clarify with DevOps instructor whether Supabase external DB satisfies Task 3 or if the Compose local-DB profile is also required during demo.)* |
| 3 | **GitOps Tooling (Docker Compose vs. ArgoCD)** | DevOps Lab Task 7 header says *GitOps using Git and Docker Compose*, while Expected Workflow / Flow Table mentions *ArgoCD* sync & rollback. | Primary container deliverable is a Dockerized API (`Dockerfile`). | **Primary deployment is Docker + Docker Compose GitOps** (`devops/gitops/`). Optional Kubernetes + ArgoCD manifests are provided under `devops/k8s/` and `devops/argocd/` for DevOps evaluation if required. *(Clarify with DevOps instructor whether ArgoCD/K8s is mandatory.)* |
| 4 | **Team Size** | Backend Proposal lists 3 members (Ali Hamza 2500033, Ammar Ishfaq 2500023, Abu Hurairah 2500027). | Semester Guideline & DevOps Lab state minimum 1, maximum 2 students. | **Flagged for instructor clarification** regarding group registration across the three courses. |
| 5 | **Role Naming (`Staff` vs `Technician`)** | Backend Proposal uses `Staff` and `/api/staff/requests`. | Master spec uses `Technician` alongside `Staff`. | Canonical role is `Technician` (displayable as Staff/Technician), and the API supports `/api/staff/requests` as an alias/primary route alongside `/api/technician/requests`. |
| 6 | **Web Frontend Hosting Model** | Proposal assumes generic web UI; DevOps treats web app as a container. | Thin Blazor Web project running as an installable **PWA**, sharing `SharedUI` and calling the REST API with zero DB secrets. | `FixFlow.Web` is a **Blazor WebAssembly Standalone PWA** (`manifest.webmanifest` + `service-worker.js`) served via Nginx container in Docker or static hosting, keeping all secrets strictly in `FixFlow.API`. |

---

## 3. Requirements Traceability Checklist

| ID | Requirement | Source | Target Layer / Project | Status |
|---|---|---|---|---|
| REQ-01 | Single C# Visual Studio solution (`FixFlow.sln`) | Guideline §4 | Root | Planned (Phase 2) |
| REQ-02 | Clean Architecture (8 projects: Domain, Application, Infrastructure, API, SharedUI, Mobile, Web, Tests) | Guideline CLO-1, Prompt | Solution | Planned (Phase 2) |
| REQ-03 | 3 Roles: Requester, Administrator, Technician (Staff) | Proposal §1, Prompt | Domain, API, UI | Planned (Phase 2–6) |
| REQ-04 | 6 Seeded Categories (IT Support, Electrical, Internet, Maintenance, Cleaning, Furniture) | Proposal §2 | Domain, Infrastructure | Planned (Phase 3) |
| REQ-05 | 4 Priorities (Low, Medium, High, Critical) | Proposal §2 | Domain | Planned (Phase 2) |
| REQ-06 | 5-State Workflow (`Pending → Assigned → In Progress → Resolved → Closed`) with backend validation | Proposal §2, §6 | Domain, Application | Planned (Phase 2–5) |
| REQ-07 | PostgreSQL on Supabase via EF Core + Npgsql + Migrations + Seed Data | Proposal §4, Guideline §4 | Infrastructure, API | Planned (Phase 3) |
| REQ-08 | Repository Pattern behind interfaces (`IRepository` / domain repositories) | Proposal §5, Guideline #2 | Application, Infrastructure | Planned (Phase 3) |
| REQ-09 | Security: Only API talks to Supabase DB; no secrets in Mobile/Web | Guideline §4 | API, Mobile, Web | Planned (Phase 4) |
| REQ-10 | JWT Authentication + Role-based Authorization + Password Hashing | Guideline #6 | Infrastructure, API | Planned (Phase 4) |
| REQ-11 | REST APIs (Auth, Requests, Categories, Users, Assignments, Updates, Stats, AI) + Typed `HttpClient` | Proposal §6, Guideline #1 | API, SharedUI | Planned (Phase 5) |
| REQ-12 | Shared Razor Class Library (`FixFlow.SharedUI`) with Navy-Blue & White SaaS UI | Guideline §4, §7 | SharedUI | Planned (Phase 6) |
| REQ-13 | .NET MAUI Blazor Hybrid (`FixFlow.Mobile`) for Android/Windows | Guideline §7 | Mobile | Planned (Phase 7) |
| REQ-14 | Blazor Web PWA (`FixFlow.Web`) with Summary Cards, Filterable Table, Live SignalR Chart/Indicator | Guideline §7 | Web, SharedUI | Planned (Phase 8) |
| REQ-15 | Local SQLite on device + offline viewing + connectivity sync | Guideline #3 | Infrastructure/Mobile | Planned (Phase 9) |
| REQ-16 | Caching Strategy (`IMemoryCache`) with expiry & explicit invalidation | Guideline #4 | Infrastructure | Planned (Phase 10) |
| REQ-17 | Background Queue (`Channel<T>` + `BackgroundService`) with retries & error handling | Guideline #5 | Infrastructure | Planned (Phase 10) |
| REQ-18 | SignalR Real-Time Updates (new requests, assignments, status changes, live dashboard chart) | Guideline #7 | API, SharedUI, Web, Mobile | Planned (Phase 11) |
| REQ-19 | AI Assistant via Microsoft Semantic Kernel + RAG (doc ingestion, chunking, embeddings, vector retrieval, RBAC) | Guideline #8 | Infrastructure, API, SharedUI | Planned (Phase 12) |
| REQ-20 | Docker containerization for API (`Dockerfile`) & Web (`Dockerfile.web`) | Guideline #9, DevOps T3 | Root / DevOps | Planned (Phase 13) |
| REQ-21 | xUnit Automated Tests (Domain, Application, API integration, Auth, Workflow) | Guideline #10 | FixFlow.Tests | Planned (Phase 14) |
| REQ-22 | DevOps Layer: Git branching/PRs, Jenkinsfile, Prometheus/cAdvisor/Grafana + alerts, GitOps + optional ArgoCD | DevOps T1–T7 | `devops/`, `.github/` | Planned (Phase 15) |
| REQ-23 | Real-User Testing Plan (≥5 users), Feedback Form, Bug Log, Viva Documentation & Diagrams | Guideline §9, Prompt P10–11 | `docs/` | Planned (Phase 16) |

---

## 4. Clean Architecture & Project Dependency Map

```text
FixFlow.Domain          (Entities, Value Objects, Enums, Workflow State Machine, Domain Exceptions)
       ▲
FixFlow.Application     (DTOs, Validators, Service Interfaces, Repository Interfaces, Use Cases)
       ▲                  ▲
FixFlow.Infrastructure  FixFlow.SharedUI (Razor Pages/Components, Typed HttpClients, SignalR Client, Auth State)
(EF Core Npgsql,          ▲                  ▲
 SQLite Sync, Cache,      │                  │
 Channel<T> Queue,   FixFlow.Mobile     FixFlow.Web
 Semantic Kernel RAG) (MAUI Blazor)    (Blazor WASM PWA)
       ▲
FixFlow.API             (Controllers, JWT Auth, SignalR Hub, DI, Swagger, Global Exception Middleware)
       ▲
FixFlow.Tests           (xUnit Domain, Application & WebApplicationFactory API Integration Tests)
```

---

## 5. Database Design (PostgreSQL on Supabase + Local SQLite)

### PostgreSQL Core & Extended Tables
1. `users`: `id` (UUID PK), `name`, `email` (Unique), `password_hash`, `role` (`Requester`, `Administrator`, `Technician`), `is_active`, `created_at`
2. `categories`: `id` (UUID PK), `name` (Unique), `description`, `is_active`, `created_at`
3. `requests`: `id` (UUID PK), `user_id` (FK → `users.id`), `category_id` (FK → `categories.id`), `assigned_technician_id` (nullable FK → `users.id`), `title`, `description`, `priority` (`Low`, `Medium`, `High`, `Critical`), `status` (`Pending`, `Assigned`, `InProgress`, `Resolved`, `Closed`), `resolution_details`, `created_at`, `updated_at`
4. `staff_assignments`: `id` (UUID PK), `request_id` (FK → `requests.id`), `staff_id` (FK → `users.id`), `assigned_by_id` (FK → `users.id`), `assigned_at`, `notes`
5. `request_updates`: `id` (UUID PK), `request_id` (FK → `requests.id`), `staff_id` (FK → `users.id`), `status`, `remarks`, `updated_at`
6. `notifications`: `id` (UUID PK), `user_id` (FK → `users.id`), `request_id` (nullable FK), `title`, `message`, `is_read`, `created_at`
7. `notification_queue_items`: `id` (UUID PK), `job_type`, `payload_json`, `status` (`Pending`, `Processing`, `Completed`, `Failed`), `retry_count`, `last_error`, `created_at`, `processed_at`
8. `knowledge_documents`: `id` (UUID PK), `title`, `source_type`, `chunk_index`, `content`, `embedding_json` (float[] stored cleanly without requiring custom pgvector extensions on free Supabase tiers, enabling fast cosine similarity in C#), `required_role`, `created_at`

---

## 6. Implementation Roadmap (Dec 14 – Dec 18, 2026)

| Date | Milestones | Fallback / Risk Mitigation |
|---|---|---|
| **Dec 14, 2026 (Day 1)** | Phase 1–5: Requirements analysis, Git repo setup, 8-project solution, Domain + Application + EF Core/Supabase migrations + seed data, JWT auth, full REST API + Swagger. | If Supabase network is temporarily unreachable, EF Core supports seamless connection-string switching to local PostgreSQL / SQLite test provider. |
| **Dec 15, 2026 (Day 2)** | Phase 6–9: `SharedUI` (navy & white SaaS theme, dashboards, request CRUD), `FixFlow.Web` PWA, `FixFlow.Mobile` MAUI Blazor Hybrid (Windows/Android), SQLite offline store & sync. | Validate Windows MAUI build locally; provide Android APK publish instructions & emulator/device steps. |
| **Dec 16, 2026 (Day 3)** | Phase 10–12: `IMemoryCache` with invalidation, `Channel<T>` + `BackgroundService` retry queue, SignalR `FixFlowHub` live dashboard updates, Semantic Kernel + RAG AI assistant. | Support both OpenAI/Azure OpenAI/Gemini-compatible endpoints AND deterministic local embedding/grounded-RAG fallback if no external API key is provided at runtime! |
| **Dec 17, 2026 (Day 4)** | Phase 13–15: Multi-stage `Dockerfile`s, `docker-compose.yml`, comprehensive `xUnit` suite (Domain, Application, Integration), `Jenkinsfile`, Prometheus/cAdvisor/Grafana alerts, GitOps & optional ArgoCD manifests. | Ensure all tests run headless in CI via `dotnet test` without requiring external cloud keys. |
| **Dec 18, 2026 (Day 5)** | Phase 16: Final deployment verification, ≥5 real-user testing log & feedback analysis, full viva documentation, diagrams, and final review. | Keep offline-first SQLite & local Docker demo ready as backup for live viva presentation. |
