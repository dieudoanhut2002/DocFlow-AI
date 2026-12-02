# DocFlow AI

**DocFlow AI** là nền tảng **Multi-Tenant B2B SaaS** tự động hóa quy trình tiếp nhận, lưu trữ, OCR, trích xuất AI, kiểm tra hợp lệ, phát hiện trùng lặp, đối chiếu 3 bên (Three-Way Matching) và phê duyệt chứng từ doanh nghiệp trên **.NET 10 LTS**, **ASP.NET Core MVC + Razor + Bootstrap 5**, **SQL Server + EF Core 10**, và **AWS Cloud**.

## Cấu trúc giải pháp
- `src/DocFlowAI.Shared`: Constants, Permissions, Result & Pagination primitives
- `src/DocFlowAI.Domain`: Entities, Enums, Domain Rules (`DocumentStateMachine`, `VietnameseTaxCodeValidator`, `FinancialCalculator`)
- `src/DocFlowAI.Application`: DTOs, Service Interfaces, Options, File Signature Validator
- `src/DocFlowAI.Infrastructure`: EF Core 10 `DocFlowDbContext`, `DatabaseInitializer` (bảo vệ LocalDB), ASP.NET Core Identity, Local & AWS Adapters (S3, SQS, Textract, Bedrock, SES), Orchestrator
- `src/DocFlowAI.Web`: MVC Dashboard, Razor UI tiếng Việt (hỗ trợ đa ngôn ngữ EN), Two-Panel Document Detail Viewer, REST API `/api/v1/*` + Swagger
- `src/DocFlowAI.Worker`: Background Worker xử lý Outbox, SQS/Local Queue, OCR & AI Pipeline
- `tests/`: `UnitTests`, `IntegrationTests`, `ArchitectureTests`, `EndToEndTests`
- `infrastructure/`: Dockerfiles, `docker-compose.yml`, Terraform IaC modules
- `docs/`: Tài liệu Sản phẩm, Kiến trúc, ADR, Cơ sở dữ liệu, Bảo mật, AWS, Triển khai & Kiểm thử

## Chạy nhanh trên máy phát triển (Không cần AWS credentials)
```powershell
dotnet restore DocFlowAI.sln
dotnet build DocFlowAI.sln
dotnet run --project src/DocFlowAI.Web
```
- Database mặc định: `(localdb)\MSSQLLocalDB` -> `DocFlowAI_Dev` (tự động tạo chỉ database này, giữ nguyên toàn bộ database khác).
- Tài khoản demo (Development): `owner@docflowai.local` / `DocFlow@Dev2026!`
- Chi tiết xem tại [docs/Deployment/Local-Setup.md](docs/Deployment/Local-Setup.md) và [docs/Deployment/AWS-Deployment.md](docs/Deployment/AWS-Deployment.md).
