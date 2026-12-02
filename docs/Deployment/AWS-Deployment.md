# DocFlow AI — AWS Deployment & Rollback Guide

## 1. Required AWS Credentials & Configuration
Do not commit credentials. Configure GitHub Actions OIDC (`AWS_DEPLOY_ROLE_ARN`), ECR registry (`ECR_REGISTRY`), ECS network config (`ECS_NETWORK_CONFIG`), and Terraform variables (`infrastructure/terraform/environments/prod/terraform.tfvars`).

## 2. Provision Infrastructure
```bash
cd infrastructure/terraform
terraform init
terraform plan -var-file="environments/prod/terraform.tfvars"
terraform apply -var-file="environments/prod/terraform.tfvars"
```

## 3. CI/CD Deployment Pipeline (`.github/workflows/ci-cd.yml`)
1. Restore, Build, and run Unit & Architecture tests.
2. Build Docker images (`Dockerfile.web`, `Dockerfile.worker`) and push to Amazon ECR.
3. Run serialized one-shot ECS task `docflowai-migrator-<env>` and wait for exit.
4. Perform ECS Fargate rolling deployment on `docflowai-web` and `docflowai-worker`.
5. Verify `/health` endpoint.

## 4. Rollback Procedure (`docs/Deployment/Rollback-Procedure.md` mirrored)
1. **Application Rollback:** Update ECS services to the previous stable task definition revision (`aws ecs update-service --task-definition docflowai-web-prod:<prev-rev>`).
2. **Database Rollback:** Restore pre-deployment RDS snapshot (`aws rds restore-db-instance-from-db-snapshot`) or deploy a forward-fix EF Core migration (`dotnet ef migrations add ...`). Never run destructive `EnsureDeleted()`.
