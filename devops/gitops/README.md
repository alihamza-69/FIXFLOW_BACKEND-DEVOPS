# FixFlow GitOps Workflow (Docker Compose + Optional ArgoCD)

## Primary GitOps Flow (Docker Compose)
1. Update the image version tag in `devops/gitops/docker-compose.gitops.yml` (e.g., `1.0.0` -> `1.0.1`).
2. Commit & push the change to GitHub:
   ```bash
   git add devops/gitops/docker-compose.gitops.yml
   git commit -m "chore(gitops): bump fixflow-api to 1.0.1"
   git push origin main
   ```
3. Roll out the versioned deployment:
   ```bash
   docker compose -f devops/gitops/docker-compose.gitops.yml up -d
   ```
4. **Git-Based Rollback**:
   ```bash
   git revert HEAD --no-edit
   docker compose -f devops/gitops/docker-compose.gitops.yml up -d
   ```

## Optional Kubernetes + ArgoCD Manifests
Included under `devops/k8s/` and `devops/argocd/` **only if required by the DevOps Lab instructor**.
Primary semester deployment remains Docker-based per the Semester Project Guideline.
