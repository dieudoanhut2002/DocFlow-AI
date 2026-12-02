# DocFlow AI — Local Setup Guide

## Prerequisites
- .NET 10 SDK (`10.0.x`)
- SQL Server LocalDB `(localdb)\MSSQLLocalDB` (or Docker Desktop for `docker-compose.yml`)

## 1. Run Locally with LocalDB (Zero AWS Credentials Required)
```powershell
dotnet restore DocFlowAI.sln
dotnet build DocFlowAI.sln
dotnet run --project src/DocFlowAI.Web
```
Optionally run the standalone worker in a second terminal (if `Worker:RunEmbeddedInDevelopment` is set to `false`):
```powershell
dotnet run --project src/DocFlowAI.Worker
```

## 2. Database Behavior
- On startup, `DatabaseInitializer` inspects `ConnectionStrings:DefaultConnection` (default `DocFlowAI_Dev` on `(localdb)\MSSQLLocalDB`), creates **only** `DocFlowAI_Dev` if missing, applies DocFlow AI EF Core migrations, verifies `__DocFlowAppIdentity`, and seeds idempotent system data.
- **Demo login (Development only):** `owner@docflowai.local` / `DocFlow@Dev2026!`
- Click **"Nhập dữ liệu mẫu (XML/PO/GR)"** on the Dashboard to load sample Vietnamese e-invoice XML, Supplier, PO, and Goods Receipt data.
