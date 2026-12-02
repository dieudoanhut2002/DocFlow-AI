# DocFlow AI — Migration Strategy

## 1. Development Workflow
Migrations are stored in `src/DocFlowAI.Infrastructure/Persistence/Migrations/`:
```powershell
dotnet ef migrations add <MigrationName> --project src/DocFlowAI.Infrastructure --startup-project src/DocFlowAI.Infrastructure --output-dir Persistence/Migrations
```
In local development, `DatabaseInitializer` runs `MigrateAsync()` safely on startup after validating `__DocFlowAppIdentity`.

## 2. Production AWS ECS Deployment
- Multiple Web/Worker ECS Fargate tasks must **never** apply migrations concurrently.
- `appsettings.Production.json` disables `AutoCreateDatabase` and `AutoApplyMigrations`.
- CI/CD (`.github/workflows/ci-cd.yml`) executes a single serialized one-shot ECS task (`docflowai-migrator-<env>`) and waits for it to stop (`aws ecs wait tasks-stopped`) before updating Web/Worker ECS services.
- Always snapshot Amazon RDS prior to schema changes (`aws rds create-db-snapshot`).
