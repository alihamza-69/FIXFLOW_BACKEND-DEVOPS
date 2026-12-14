# FixFlow — Viva Preparation Notes (CLO-1, CLO-2 & DevOps)

Simple, clear explanations prepared for the Proposal Viva and Final Project Viva.

---

## 1. Why Clean Architecture?
- **FixFlow.Domain** holds core business rules (`RequestWorkflowRules`) and entities without knowing anything about PostgreSQL, HTTP, or UI.
- **FixFlow.Application** defines interfaces (`IServiceRequestRepository`, `ICacheService`, `IBackgroundTaskQueue`, `IRagAiService`) and use-case services.
- **FixFlow.Infrastructure** implements those interfaces with EF Core (Npgsql), `IMemoryCache`, `Channel<T>`, and Semantic Kernel.
- **FixFlow.API** exposes REST endpoints and SignalR hubs.
- **FixFlow.SharedUI** writes every screen once and reuses it across **FixFlow.Web (PWA)** and **FixFlow.Mobile (MAUI)**.

## 2. How Supabase PostgreSQL Security Is Enforced
- Only `FixFlow.API` holds the PostgreSQL connection string (via environment variables / `.env`, never committed to Git).
- `FixFlow.Mobile` and `FixFlow.Web` communicate strictly over HTTPS/REST + JWT tokens; zero DB credentials exist in client binaries.

## 3. Caching Strategy (`IMemoryCache`)
- **What is cached:** Active & all `Categories` (15-minute TTL) and role-scoped `DashboardStatsDto` (2-minute TTL).
- **Why:** Categories rarely change, and dashboard aggregation runs on every dashboard load.
- **Invalidation:** Creating/updating a category removes category keys and `dashboard:stats:*` keys; creating, assigning, updating, or deleting any request invalidates `dashboard:stats:*` immediately so charts never go stale.

## 4. Background Queue (`Channel<T>` + `BackgroundService`)
- When a request is created, assigned, or updated, `ServiceRequestService` writes a `BackgroundJobWorkItem` into a bounded `Channel<T>` so the HTTP API responds quickly.
- `NotificationQueueBackgroundService` consumes items asynchronously, persists a `NotificationQueueItem` audit record, creates the user's `Notification`, pushes it via SignalR, and retries failed deliveries up to 3 times with backoff.

## 5. SignalR Real-Time Updates
- Authenticated clients connect to `/hubs/fixflow` passing their JWT token in `access_token`.
- The hub assigns connections to `user:{userId}` and `role:{role}` groups.
- When a request is created, assigned, or updated, `SignalRRealtimeNotifier` broadcasts `RequestCreated` / `RequestAssigned` / `RequestUpdated`, automatically refreshing dashboards and live distribution charts without page reload.

## 6. Local SQLite Offline Sync (Mobile)
- `SqliteLocalOfflineStore` persists synced `ServiceRequestDto`, `ServiceRequestDetailDto`, and `CategoryDto` tables inside `FileSystem.AppDataDirectory/fixflow_offline.db`.
- If a network call throws `HttpRequestException`, `FixFlowApiClient` falls back to SQLite reads and queues new submitted requests in `pending_offline_requests`. When connectivity returns, clicking **Sync** uploads queued requests and refreshes the local cache.

## 7. Semantic Kernel + RAG AI Assistant
- **Ingestion & Chunking:** Documentation and SOPs are split into overlapping 90-word chunks (`SemanticKernelRagService.ChunkText`).
- **Embeddings & Vector Retrieval:** Each chunk is embedded into a 256-dim vector and stored in `knowledge_documents`. At query time, cosine similarity ranks the top-K relevant document chunks AND live authorized requests.
- **Permission Safety:** A Requester's query only searches that Requester's own requests; a Technician only sees assigned requests; an Admin sees all requests.
- **LLM Grounding:** Semantic Kernel (`Kernel` + `IChatCompletionService`) generates grounded answers when `AI:ApiKey` is configured, and gracefully falls back to deterministic local grounded RAG synthesis if running offline/without external keys.

## 8. DevOps Highlights & Document Conflict Notes
- **Jenkinsfile** automates Checkout → Build → `dotnet test` → Secret Scan → Docker build → `docker compose up -d` → `/health` smoke check.
- **Monitoring:** `cAdvisor` + `Prometheus` + `Grafana` (`devops/`) track container CPU, memory, and FixFlow `/metrics`, with two Prometheus alert rules (`FixFlowApiDown`, `HighContainerCpuUsage`).
- **GitOps:** `devops/gitops/docker-compose.gitops.yml` manages versioned tags and `git revert` rollbacks (with optional K8s/ArgoCD manifests under `devops/k8s/` and `devops/argocd/`).
- **Clarifications flagged for instructors:** (1) Team size is 3 in Proposal vs 1–2 in Semester/DevOps guidelines; (2) Primary deployment connects Dockerized API to Supabase PostgreSQL, with `docker-compose.devops.yml` provided if local DB container demo is required; (3) Primary GitOps uses Docker Compose, with ArgoCD manifests provided if required.
