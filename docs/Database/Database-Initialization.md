# DocFlow AI — Database Initialization & LocalDB Safety

## 1. LocalDB Protection Policy
Existing databases on `(localdb)\MSSQLLocalDB` belonging to other applications are never touched, queried for modification, or dropped. DocFlow AI uses its own dedicated database configured via `ConnectionStrings:DefaultConnection` (default: `DocFlowAI_Dev`).

## 2. Startup Initialization Flow (`DatabaseInitializer`)
1. Read `ConnectionStrings:DefaultConnection` and `Database` options (`AutoCreateDatabase`, `AutoApplyMigrations`, `SeedInitialData`) from `IConfiguration` (overridable via `ConnectionStrings__DefaultConnection`, `Database__*`).
2. Validate connection string via `SqlConnectionStringBuilder` (rejects empty strings, missing `DataSource`, missing `InitialCatalog`, system DBs `master`/`tempdb`/`model`/`msdb`, or invalid identifier characters).
3. Connect to `master` and check `DB_ID(@dbName)`.
4. If missing and `AutoCreateDatabase=true`, execute safely quoted `CREATE DATABASE [TargetDb]`.
5. If existing:
   - Check `dbo.__DocFlowAppIdentity` for `ApplicationKey = 'DocFlowAI'`.
   - If missing and the database already contains user tables (`sys.tables WHERE is_ms_shipped = 0`), **halt startup safely (`SAFETY STOP`)** and refuse to migrate an unrelated database.
6. Apply EF Core migrations via `await dbContext.Database.MigrateAsync(ct)`. `EnsureDeleted()` is **never** used.
7. Update `__DocFlowAppIdentity` and idempotently seed system Permissions, Roles, DocumentTypes, and SubscriptionPlans.

## 3. Troubleshooting
- **Error `SAFETY STOP`:** `DefaultConnection` points to a non-empty database without `__DocFlowAppIdentity`. Change `Database=...` in `appsettings.json` to `DocFlowAI_Dev` or another dedicated name.
- **Permission errors in Production:** Set `Database:AutoCreateDatabase=false` and `Database:AutoApplyMigrations=false` on Web/Worker containers (`appsettings.Production.json`), and execute migrations via the dedicated CI/CD `docflowai-migrator` ECS task.
