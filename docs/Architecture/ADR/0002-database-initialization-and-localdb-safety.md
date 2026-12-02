# ADR-0002: Safe Database Initialization & LocalDB Isolation

- **Status:** Accepted
- **Date:** 2026-12-02

## Context
The development machine runs `(localdb)\MSSQLLocalDB` with multiple unrelated databases (`EcommerceDb`, `NgocHienFashionDB`, `ABCBookShopDb`, `OcrDocumentDb`, `SmartHospitalDb`, `SmartRestaurantDb_v6`). Destructive EF Core calls or misconfigured migrations could harm existing data.

## Decision
1. Never call `EnsureDeleted()` anywhere in application or initialization code.
2. Read `DefaultConnection` and `Database` options from `IConfiguration` only; fail safely on invalid/incomplete connection strings.
3. Check target database existence via `master` (`DB_ID(@dbName)`). Create only if missing and `AutoCreateDatabase=true`, using strictly validated bracket-quoted identifiers.
4. Maintain an identity marker table `__DocFlowAppIdentity` (`ApplicationKey = 'DocFlowAI'`). If an existing target database is non-empty and lacks this marker, refuse to apply migrations and raise a clear diagnostic error.
5. Integration tests must always use uniquely named disposable databases (`DocFlowAI_Test_<guid>`) and clean up only their own database.

## Consequences
- Zero risk to unrelated LocalDB databases.
- Idempotent startup across restarts and safe production migration separation.
