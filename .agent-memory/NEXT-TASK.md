# DocFlow AI — Next Task & Handoff

## Current State
All Phases 1–6 have been implemented, compiled with 0 errors, and verified with 21 automated tests plus a live local HTTP + LocalDB startup smoke test.

## Remaining Tasks (Only When AWS Credentials & Deployment Target Are Provided)
1. Provision AWS resources using `infrastructure/terraform/` (`terraform init`, `terraform plan`, `terraform apply`) with environment-specific `.tfvars` and Secrets Manager values.
2. Build and push Docker images (`Dockerfile.web`, `Dockerfile.worker`) to Amazon ECR and configure GitHub Actions OIDC variables (`AWS_DEPLOY_ROLE_ARN`, `ECR_REGISTRY`, `ECS_NETWORK_CONFIG`, `PUBLIC_HEALTH_URL`).
3. Verify live AWS adapters (`Storage:Provider=AWS`, `Ocr:Provider=AWS`, `Ai:Provider=AWS`, `Queue:Provider=AWS`, `Email:Provider=AWS`) against real Vietnamese invoices in Textract/Bedrock and measure OCR/AI accuracy.
4. Run `scripts/k6-load-test.js` against staging environment.
