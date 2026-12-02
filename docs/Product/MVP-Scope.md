# DocFlow AI — MVP Scope & Phased Delivery

## Phase 1 — Working SaaS Foundation
- Solution structure (`Shared`, `Domain`, `Application`, `Infrastructure`, `Web`, `Worker`, and 4 test projects)
- Safe LocalDB / SQL Server initialization (`DocFlowAI_Dev`) with identity marker (`__DocFlowAppIdentity`)
- ASP.NET Core Identity + Cookie + JWT/Bearer + Permission-based RBAC + Multi-tenancy
- Company profile, user/invitation management, role & permission management, audit logging
- Executive dashboard with real DB aggregations & filters
- File storage abstraction (`IFileStorageService`: Local + S3)

## Phase 2 — Document Processing
- Single/multi/drag-drop/batch document upload with extension, MIME, and magic-byte validation
- Document list with filters, sorting, pagination, bulk actions, Excel export
- Two-panel Document Detail viewer (PDF/image zoom/rotate + bounding box highlighting)
- Outbox pattern + Processing queue (`DevelopmentQueueService` + `SqsProcessingQueueService`) + Worker
- `IOcrService` (`LocalDevelopmentOcrService` with PdfPig + Vietnamese XML parser, `AmazonTextractOcrService`)

## Phase 3 — AI Extraction & Validation
- `IAiExtractionService` (`RuleBasedExtractionService` + `AmazonBedrockExtractionService`)
- Confidence scores, source geometry, manual field correction with audit history
- Configurable validation engine (required fields, line/tax/total math, Vietnamese MST)
- Multi-signal duplicate detection & Duplicate Review UI

## Phase 4 — Procurement & Reconciliation
- Supplier management (CRUD, Excel import/export, statistics)
- Purchase Orders & Goods Receipts (partial receipt, discrepancy tracking, Excel import)
- Three-Way Matching engine (PO + GR + Invoice) & Discrepancy comparison UI

## Phase 5 — Approval & Reporting
- Configurable multi-level approval workflow, delegation, deadlines, inbox & history
- Notification system (in-app, email via SES/Local, Telegram extension point)
- 12 analytical reports with Excel & PDF export + Demo Dataset importer

## Phase 6 — SaaS & Production Readiness
- Subscription plans (`Free`, `Starter`, `Business`, `Enterprise`), usage quotas, billing records, `IPaymentGateway`
- Versioned `/api/v1/*` REST API + Swagger/OpenAPI
- Dockerfiles, Docker Compose, Terraform IaC, GitHub Actions CI/CD, security/load/E2E tests
