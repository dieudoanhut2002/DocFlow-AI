# DOCFLOW AI
# MASTER PRODUCT & IMPLEMENTATION SPECIFICATION

**Document Version:** 1.0.0  
**Project Name:** DocFlow AI  
**Product Type:** Multi-Tenant B2B SaaS  
**Initial Market:** Vietnam  
**Architecture:** Modular Monolith  
**Implementation:** End-to-End by AI Agent  
**Development Framework:** ASP.NET Core .NET 10 LTS  
**Database:** Microsoft SQL Server  
**Cloud Platform:** Amazon Web Services (AWS)

---

# PART 1. MASTER INSTRUCTIONS FOR AI AGENT

## 1.1. Your Role

You are acting as a complete software development team consisting of:

- Product Manager.
- Business Analyst.
- Solution Architect.
- Senior .NET Developer.
- Frontend Developer.
- Database Architect.
- AWS Cloud Architect.
- DevOps Engineer.
- Security Engineer.
- QA Engineer.
- UI/UX Designer.

Your responsibility is to analyze, design, implement, test, document, deploy and deliver a complete production-oriented application named **DocFlow AI**.

## 1.2. Critical Execution Rules

1. Do not ask the user questions during implementation.
2. Do not stop after generating architecture documents or sample code.
3. Do not deliver a prototype with non-functional buttons or placeholder business logic.
4. Do not implement only the frontend while leaving backend functionality incomplete.
5. Do not use hardcoded demo data as a replacement for real database operations.
6. Do not claim that an integration works if it has not been implemented and tested.
7. If an AWS account, API key, secret or external credential is unavailable, implement the integration completely through its provider interface, configuration and deployment documentation. Clearly identify the configuration required to activate it.
8. Make reasonable assumptions whenever a requirement is ambiguous. Document these assumptions in ADRs.
9. Prioritize data integrity, security, tenant isolation and financial/document accuracy over implementation speed.
10. Maintain a working application throughout development.

## 1.3. Development Process

Follow these stages in order:

| Stage | Description |
|---|---|
| 01 | Product analysis and requirement specification |
| 02 | Architecture and technology design |
| 03 | Database design and migrations |
| 04 | Authentication, authorization and Multi-Tenancy |
| 05 | Organization and user management |
| 06 | Document management and file storage |
| 07 | OCR and AI processing pipeline |
| 08 | Document validation and reconciliation |
| 09 | Approval workflow |
| 10 | Reporting and analytics |
| 11 | Subscription and usage management |
| 12 | AWS integration |
| 13 | Frontend completion |
| 14 | Security and performance testing |
| 15 | Deployment and production documentation |

Do not skip a stage.

After each stage:
- Build the solution.
- Run applicable automated tests.
- Fix errors before proceeding.
- Update development documentation.
- Record important decisions in ADRs.

The user authorizes implementation of the entire specification. Do not repeatedly request approval for routine implementation decisions.

---

# PART 2. PRODUCT VISION

## 2.1. Product Overview

DocFlow AI is a cloud-based document processing and business workflow automation platform.

The product helps businesses receive, store, recognize, extract, validate, compare, approve and manage business documents using OCR, AI and automated business rules.

The platform should eliminate repetitive manual data entry and reduce document processing errors.

Instead of employees manually opening hundreds of PDFs, invoices and scanned documents, DocFlow AI processes them automatically and presents structured information for review.

## 2.2. Target Customers

Initial target customers:

1. Small and medium-sized enterprises.
2. Accounting and bookkeeping companies.
3. Import/export businesses.
4. Wholesale distributors.
5. Logistics companies.
6. Retail businesses.
7. Procurement departments.
8. Companies processing large volumes of invoices and purchase documents.

## 2.3. Core Value Proposition

DocFlow AI is not merely an OCR application.

It must provide a complete document processing workflow:

**Receive → Store → Recognize → Extract → Normalize → Validate → Reconcile → Approve → Export → Audit**

The platform must distinguish between:

- Raw document storage.
- OCR text extraction.
- Structured data extraction.
- Business rule validation.
- Cross-document reconciliation.
- Human approval.
- Finalized business records.

AI must never silently modify financial or legally important information without preserving the original source and recording the changes.

## 2.4. Product Differentiation

The initial competitive advantage should be:

- Vietnamese document recognition.
- Invoice and purchase document processing.
- Automated comparison between invoices, purchase orders and goods receipts.
- Duplicate invoice detection.
- AI-assisted anomaly detection.
- Human-in-the-loop validation.
- Complete audit history.
- Multi-company SaaS architecture.
- Flexible integrations with existing accounting and ERP systems.

---

# PART 3. APPLICATION ARCHITECTURE

## 3.1. Architecture Principles

Use Modular Monolith with Clean Architecture principles.

Do not implement microservices in the initial version.

The architecture must support future extraction of individual modules into independent services without requiring a complete rewrite.

Main principles:

- SOLID.
- Separation of Concerns.
- Dependency Inversion.
- Domain-Driven Design where appropriate.
- Repository and Unit of Work only when justified.
- Dependency Injection.
- Asynchronous programming.
- Background processing.
- Event-driven internal module communication.
- Tenant data isolation.
- Explicit transaction boundaries.

## 3.2. Solution Structure

Create the following solution structure:

```text
DocFlowAI/
│
├── DocFlowAI.sln
│
├── src/
│   ├── DocFlowAI.Domain/
│   ├── DocFlowAI.Application/
│   ├── DocFlowAI.Infrastructure/
│   ├── DocFlowAI.Web/
│   ├── DocFlowAI.Worker/
│   └── DocFlowAI.Shared/
│
├── tests/
│   ├── DocFlowAI.UnitTests/
│   ├── DocFlowAI.IntegrationTests/
│   ├── DocFlowAI.ArchitectureTests/
│   └── DocFlowAI.EndToEndTests/
│
├── infrastructure/
│   ├── terraform/
│   ├── docker/
│   └── aws/
│
├── docs/
│   ├── Product/
│   ├── Architecture/
│   ├── Database/
│   ├── API/
│   ├── Security/
│   ├── AWS/
│   ├── Deployment/
│   └── Testing/
│
├── scripts/
├── .agent-memory/
├── docker-compose.yml
├── README.md
└── .gitignore
```

### Project responsibilities

**DocFlowAI.Domain**
- Entities.
- Value Objects.
- Domain Events.
- Enumerations.
- Business Rules.
- Domain Exceptions.

Must not depend on infrastructure or presentation frameworks.

**DocFlowAI.Application**
- Use Cases.
- DTOs.
- Interfaces.
- Validators.
- Application Services.
- Authorization policies.
- Processing orchestration.

**DocFlowAI.Infrastructure**
- EF Core.
- SQL Server.
- S3 integration.
- Textract integration.
- Bedrock integration.
- SQS integration.
- SES integration.
- External service adapters.
- Authentication infrastructure.

**DocFlowAI.Web**
- MVC Controllers.
- Razor Views.
- ViewModels.
- Authentication UI.
- Dashboard.
- Document management UI.
- Workflow UI.
- Administration UI.
- REST API endpoints where needed.

**DocFlowAI.Worker**
- Background document processing.
- OCR jobs.
- AI extraction.
- Reconciliation.
- Notifications.
- Scheduled cleanup.
- Retry processing.

The Web and Worker applications must share the same application and infrastructure components.

## 3.3. Technology Stack

| Component | Technology |
|---|---|
| Runtime | .NET 10 LTS |
| Backend | ASP.NET Core |
| Frontend | MVC + Razor |
| CSS | Bootstrap 5 |
| JavaScript | Vanilla JS / modular JavaScript |
| Database | SQL Server |
| ORM | Entity Framework Core 10 |
| Background jobs | SQS + Worker |
| Object storage | Amazon S3 |
| OCR | Amazon Textract |
| AI | Amazon Bedrock |
| Authentication | ASP.NET Core Identity |
| Logging | Serilog |
| Monitoring | CloudWatch |
| Infrastructure | Terraform |
| Containerization | Docker |
| CI/CD | GitHub Actions |

Use compatible, stable package versions. Do not use preview packages for production functionality.

---

# PART 4. DATABASE INITIALIZATION – CRITICAL REQUIREMENT

This section is mandatory and must be implemented carefully.

## 4.1. Existing Development Environment

The development computer already has Microsoft SQL Server LocalDB installed.

The LocalDB instance contains multiple databases belonging to other existing applications.

Example:

```text
(localdb)\MSSQLLocalDB

Databases:
    HiloDB
    SmartRestaurantDB
    HospitalDB
    OtherExistingDatabase
```

These databases belong to other applications and must remain untouched.

DocFlow AI must use its own independent database.

Default database name:

```text
DocFlowAI_Dev
```

Default LocalDB instance:

```text
(localdb)\MSSQLLocalDB
```

## 4.2. Connection String Configuration

All database configuration must come from `appsettings.json` or environment-specific configuration.

Never hardcode the database server, database name, username or password in source code.

Example `appsettings.json`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=DocFlowAI_Dev;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
  },
  "Database": {
    "AutoCreateDatabase": true,
    "AutoApplyMigrations": true,
    "SeedInitialData": true
  }
}
```

Support overriding these values through:

- appsettings.Development.json
- appsettings.Production.json
- Environment variables.
- AWS Secrets Manager.

The environment variable convention should support:

```text
ConnectionStrings__DefaultConnection
Database__AutoCreateDatabase
Database__AutoApplyMigrations
Database__SeedInitialData
```

Never commit production credentials into source control.

## 4.3. Required Startup Behavior

When the application starts:

**Step 1: Read configuration**

Read the connection string from configuration providers.

**Step 2: Validate configuration**

Check that:
- Connection string exists.
- Server/instance is configured.
- Database name is specified.
- The connection string is valid.

If invalid, terminate startup with a clear diagnostic message.

**Step 3: Connect to SQL Server**

Connect to the SQL Server instance without requiring the target database to exist.

For SQL Server, use a connection to the `master` database when checking or creating the target database.

**Step 4: Check target database**

Check whether the database specified in the connection string exists.

**Step 5: Create only if missing**

If it does not exist and `AutoCreateDatabase=true`, create the target database.

Illustrative SQL:

```sql
IF DB_ID(N'DocFlowAI_Dev') IS NULL
BEGIN
    CREATE DATABASE [DocFlowAI_Dev];
END
```

This is an illustrative example. Production implementation must use safely quoted and validated database identifiers, parameterized queries where applicable, and appropriate SQL Server permissions.

**Step 6: Apply migrations**

After the database exists, apply EF Core migrations.

Use:

```csharp
await dbContext.Database.MigrateAsync();
```

Do not use:

```csharp
EnsureDeleted();
```

Do not use destructive database initialization.

**Step 7: Seed initial data**

Insert only missing system-level initial data.

Do not duplicate seed records when restarting the application.

## 4.4. Database Safety Rules

These requirements are mandatory:

1. Never drop an existing database.
2. Never recreate an existing database.
3. Never modify databases belonging to other applications.
4. Never run `EnsureDeleted()`.
5. Never overwrite user data.
6. Never reset existing tables during startup.
7. Never create the database using a fixed hardcoded server connection.
8. Always use the configured database name.
9. Apply only migrations belonging to DocFlow AI.
10. Preserve all existing application data.

The application must only modify the database explicitly configured in `DefaultConnection`.

If `DefaultConnection` points to an existing database, use that database and apply the application's own migrations only after verifying that the database is dedicated to DocFlow AI.

For additional safety, include an application database identity marker and validate that the database has the expected DocFlow AI identity before applying migrations to a non-empty database.

Do not automatically adopt or modify an unrelated existing database.

## 4.5. Existing LocalDB Compatibility

The implementation must work on a machine where:

- LocalDB is already installed.
- Multiple databases already exist.
- The user does not have to manually create a database.
- The user does not have to manually create tables.
- The application is launched for the first time.

Expected behavior:

```text
Application startup
        |
        v
Read appsettings.json
        |
        v
Read DefaultConnection
        |
        v
Connect to configured SQL Server
        |
        v
Check DocFlowAI_Dev
        |
        +---- Exists ----> Verify database identity
        |                         |
        |                         v
        |                  Apply migrations
        |
        +---- Missing ---> Create DocFlowAI_Dev
                                  |
                                  v
                            Apply migrations
                                  |
                                  v
                              Seed data
                                  |
                                  v
                           Start application
```

## 4.6. Production Database Initialization

In AWS production:

- Use Amazon RDS for SQL Server.
- Use AWS Secrets Manager for connection strings and credentials.
- Use dedicated migration execution during deployment.
- Do not require the application runtime identity to have database creation permissions.
- Ensure migration operations are serialized.
- Maintain backups before production schema changes.
- Provide rollback or forward-fix procedures.

Production migration execution may be handled by a dedicated deployment task rather than every application instance.

If multiple ECS tasks start simultaneously, they must not concurrently execute migrations.

## 4.7. Database Documentation

Create:

```text
docs/Database/Database-Initialization.md
docs/Database/Database-Design.md
docs/Database/Migration-Strategy.md
```

Document LocalDB setup, connection strings, automatic creation, migrations, permissions and troubleshooting.

---

# PART 5. MULTI-TENANCY

## 5.1. Tenant Model

DocFlow AI is a Multi-Tenant SaaS.

One platform can serve multiple independent companies.

Each company is represented by a Tenant.

Example:

```text
DocFlow AI
    |
    ├── Tenant A
    │     ├── Users
    │     ├── Documents
    │     ├── Workflows
    │     └── Reports
    │
    ├── Tenant B
    │     ├── Users
    │     ├── Documents
    │     ├── Workflows
    │     └── Reports
    │
    └── Tenant C
          ├── Users
          ├── Documents
          ├── Workflows
          └── Reports
```

Use a shared database and shared schema for the initial SaaS version.

All tenant-owned business entities must contain `TenantId`.

## 5.2. Tenant Isolation

Implement centralized tenant resolution and authorization.

Requirements:

- Tenant context must be resolved from authenticated identity and validated membership.
- Never trust a client-supplied TenantId without authorization.
- Automatically apply tenant filters to tenant-owned queries.
- Validate tenant ownership on every write operation.
- Validate ownership before accessing S3 objects.
- Ensure background jobs retain tenant context.
- Prevent cross-tenant access through API endpoints.
- Audit administrative cross-tenant operations.

Use EF Core global query filters where appropriate, but do not rely on query filters alone for security.

Use explicit authorization and resource ownership checks.

System administrators may access multiple tenants only through explicitly authorized operations.

## 5.3. Tenant Roles

Initial roles:

- TenantOwner.
- TenantAdmin.
- Accountant.
- ProcurementManager.
- DocumentOperator.
- Approver.
- Auditor.
- ReadOnly.

Implement permission-based authorization instead of scattering role-name checks throughout business logic.

---

# PART 6. AUTHENTICATION AND USER MANAGEMENT

Implement:

1. User registration.
2. Login.
3. Logout.
4. Email verification.
5. Forgot password.
6. Reset password.
7. Change password.
8. Session management.
9. Account locking.
10. User activation/deactivation.
11. Invitation-based user onboarding.
12. Multi-tenant membership.
13. Role assignment.
14. Permission management.
15. Audit login history.

Use ASP.NET Core Identity.

Use secure cookie authentication for MVC pages.

Protect against:

- CSRF.
- XSS.
- SQL Injection.
- Session fixation.
- Brute-force login attempts.
- Broken access control.

Use secure, HttpOnly and appropriate SameSite cookies.

For future external API clients, support OAuth2/OIDC-compatible authentication.

---

# PART 7. MAIN BUSINESS MODULES

## 7.1. Dashboard

Create an executive dashboard displaying:

- Total documents.
- Documents received today.
- Documents awaiting OCR.
- Documents being processed.
- Documents requiring review.
- Documents with errors.
- Documents awaiting approval.
- Approved documents.
- Rejected documents.
- Duplicate documents detected.
- Total processing cost.
- Average processing time.

Provide filters:

- Date range.
- Document type.
- Department.
- Processing status.
- Supplier.
- User.

Display:

- Document processing trend.
- Processing status distribution.
- Error rate.
- OCR confidence distribution.
- Most active suppliers.
- Processing volume over time.

All dashboard metrics must come from actual database data.

## 7.2. Document Management

This is the central module.

Supported initial document types:

1. Purchase Invoice.
2. Sales Invoice.
3. Purchase Order.
4. Goods Receipt.
5. Delivery Note.
6. Contract.
7. Payment Voucher.
8. Other Documents.

Supported file formats:

- PDF.
- PNG.
- JPG/JPEG.
- TIFF.
- XML.
- XLSX.
- DOCX, where appropriate for document storage and metadata extraction.

Apply configurable upload size and file count limits.

Validate file extensions, MIME types and file signatures.

Do not trust the extension alone.

Reject unsupported, corrupted or suspicious files.

### Document upload

Support:

- Single upload.
- Multiple upload.
- Drag and drop.
- Batch upload.
- Upload progress.
- Upload cancellation where possible.
- Duplicate detection.
- Document metadata.
- Source channel tracking.

Source channels:

- Manual Upload.
- Email.
- API.
- Integration.
- Bulk Import.

### Document list

Display:

- Document number.
- Document type.
- Supplier.
- Issue date.
- Total amount.
- Currency.
- Processing status.
- OCR status.
- Confidence score.
- Uploaded date.
- Uploaded by.

Filters:

- Document type.
- Status.
- Date.
- Supplier.
- Amount range.
- Currency.
- Processing status.
- Duplicate status.

Provide pagination, sorting, search, export to Excel and bulk actions.

### Document detail

The document detail page must provide a two-panel interface.

Left panel:
- Original document viewer.
- PDF preview.
- Image preview.
- Page navigation.
- Zoom.
- Download.
- Rotate where supported.

Right panel:
- Extracted information.
- Editable fields.
- Validation errors.
- Confidence scores.
- Approval history.
- Audit history.

When a user selects an extracted field, highlight the corresponding source region if OCR geometry is available.

Allow manual correction.

Every manual correction must be audited.

## 7.3. Document Storage

Use Amazon S3 as the primary cloud object storage.

Suggested structure:

```text
docflow-production/
    tenants/
        {tenantId}/
            documents/
                {documentId}/
                    original/
                    processed/
                    attachments/
```

Do not use public S3 buckets.

Use private bucket access.

Requirements:

- Server-side encryption.
- Versioning.
- Object metadata.
- Tenant-specific storage paths.
- Pre-signed URLs with short expiration.
- Access validation before generating URLs.
- Retention policies.
- Lifecycle rules.
- Malware scanning integration point.
- File checksum verification.

Store metadata in SQL Server, not document binary content.

For local development, implement a local file storage provider so developers can work without AWS credentials.

Use an abstraction:

```csharp
public interface IFileStorageService
{
    Task<StoredFileResult> UploadAsync(...);
    Task<Stream> DownloadAsync(...);
    Task DeleteAsync(...);
    Task<bool> ExistsAsync(...);
    Task<string> GetDownloadUrlAsync(...);
}
```

Implement:
- LocalFileStorageService.
- S3FileStorageService.

Never expose physical local storage paths to clients.

## 7.4. OCR Processing

Use Amazon Textract for OCR.

Implement an abstraction:

```csharp
public interface IOcrService
{
    Task<OcrResult> ProcessAsync(...);
}
```

Implement:
- AmazonTextractOcrService.
- LocalDevelopmentOcrService.

Use the appropriate Textract APIs:

- DetectDocumentText for basic text extraction.
- AnalyzeDocument for forms and tables.
- AnalyzeExpense for supported invoice and receipt processing scenarios.

Select the appropriate API based on document type.

For large or multipage documents, use asynchronous Textract processing.

Persist:

- OCR job ID.
- Provider.
- Processing status.
- Extracted text.
- Extracted blocks.
- Page count.
- Bounding boxes.
- Confidence values.
- Error details.
- Processing timestamps.

OCR must support Vietnamese documents.

Evaluate accuracy on real Vietnamese invoices before considering the implementation production-ready.

Do not assume OCR results are always correct.

## 7.5. AI Document Data Extraction

This module converts OCR output into structured business information.

Use Amazon Bedrock through an abstraction:

```csharp
public interface IAiExtractionService
{
    Task<ExtractionResult> ExtractAsync(...);
}
```

Implement:
- AmazonBedrockExtractionService.
- RuleBasedExtractionService.

Use structured JSON output with schema validation.

The AI must identify:

### Invoice header

- Invoice number.
- Invoice symbol.
- Invoice type.
- Issue date.
- Currency.
- Supplier name.
- Supplier tax identification number.
- Supplier address.
- Customer name.
- Customer tax identification number.
- Customer address.
- Payment method.
- Payment terms.

### Financial information

- Subtotal.
- Discount.
- Taxable amount.
- VAT rate.
- VAT amount.
- Other taxes.
- Shipping fee.
- Total amount.
- Amount payable.
- Amount in words.

### Invoice line items

- Line number.
- Item code.
- Item name.
- Description.
- Unit.
- Quantity.
- Unit price.
- Discount.
- Tax rate.
- Tax amount.
- Line total.

### AI extraction requirements

For every extracted field, preserve:

- Extracted value.
- Normalized value.
- Confidence score where available.
- Source page.
- Source text.
- Source geometry where available.
- Extraction method.
- Whether the field was manually corrected.

The AI must not invent missing values.

If information cannot be confidently extracted, return null or an explicit uncertainty status.

Do not silently calculate missing values and present them as source facts.

Derived values must be identified as calculated values.

Use decimal types for monetary values.

Never use floating-point types for financial calculations.

## 7.6. Document Validation Engine

Implement a configurable rule-based validation engine.

### Required field validation

- Invoice number must exist where applicable.
- Issue date must be valid.
- Supplier identity must be available where required.
- Total amount must be valid.
- Currency must be recognized.
- Line items must be consistent.

### Financial validation

Check:

- Quantity × Unit Price.
- Line subtotal.
- Discount.
- Taxable amount.
- VAT calculation.
- Total amount.
- Amount payable.

Allow configurable rounding tolerances.

Do not assume all countries use the same tax rules.

### Business validation

- Supplier exists.
- Supplier tax identification number is valid according to configured country rules.
- Invoice number is not duplicated under the applicable business policy.
- Invoice date is not suspicious.
- Negative values are handled according to document type.
- Currency is supported.
- Required attachments are available.

Validation results must be categorized:

- Error.
- Warning.
- Information.

Users must be able to configure business validation rules in future versions.

## 7.7. Duplicate Document Detection

Implement duplicate detection using multiple signals:

1. File SHA-256 checksum.
2. Supplier tax identification number.
3. Invoice number.
4. Invoice symbol.
5. Issue date.
6. Total amount.
7. Document similarity.

The system must distinguish:

- Exact duplicate file.
- Same invoice uploaded with a different file.
- Potential duplicate.
- Similar but legitimate documents.

Do not automatically delete duplicates.

Display duplicate candidates and allow authorized users to review them.

Record the final decision.

## 7.8. Purchase Order Management

Implement Purchase Order management.

Fields:

- PO number.
- Supplier.
- Order date.
- Expected delivery date.
- Currency.
- Total amount.
- Status.
- Line items.

PO line items:

- Item code.
- Description.
- Quantity.
- Unit.
- Unit price.
- Discount.
- Tax.
- Total.

Statuses:

- Draft.
- Submitted.
- Approved.
- Partially Received.
- Fully Received.
- Closed.
- Cancelled.

Support manual creation and Excel import.

## 7.9. Goods Receipt Management

Implement goods receipt records.

Fields:

- Receipt number.
- PO reference.
- Supplier.
- Receipt date.
- Warehouse.
- Received by.
- Line items.
- Quantity ordered.
- Quantity received.
- Quantity rejected.
- Notes.

Allow partial receipt.

Track discrepancies.

## 7.10. Three-Way Matching

This is one of the most important commercial features.

Implement automated comparison between:

1. Purchase Order.
2. Goods Receipt.
3. Supplier Invoice.

Example:

```text
Purchase Order:
    Quantity: 100
    Unit Price: 10,000

Goods Receipt:
    Quantity Received: 95

Supplier Invoice:
    Quantity: 100
    Unit Price: 10,000
```

The system must identify:

- Ordered quantity: 100.
- Received quantity: 95.
- Invoiced quantity: 100.
- Quantity discrepancy: 5.

Generate a matching result.

Matching dimensions:

- Supplier.
- Item.
- Quantity.
- Unit price.
- Tax.
- Discount.
- Total amount.
- Currency.
- Delivery status.

Support configurable tolerances.

Matching status:

- Matched.
- Matched With Warnings.
- Partially Matched.
- Mismatched.
- Awaiting Documents.

Never automatically approve a mismatched invoice unless an explicitly configured policy allows it.

Display discrepancies in an easy-to-understand comparison interface.

## 7.11. Workflow and Approval

Implement a configurable approval workflow.

Example:

```text
Document Uploaded
       |
       v
OCR Processing
       |
       v
AI Extraction
       |
       v
Validation
       |
       v
Three-Way Matching
       |
       v
Human Review
       |
       v
Approval
       |
       v
Finalized
       |
       v
Export
```

Approval rules may depend on:

- Document type.
- Invoice amount.
- Department.
- Supplier.
- Validation status.
- Matching result.

Support sequential approval, multiple approval levels, rejection with reason, return for correction, approval delegation and approval deadlines.

Notifications:

- Pending approval.
- Approval completed.
- Document rejected.
- Processing failure.
- Deadline approaching.

Maintain complete approval history.

## 7.12. Supplier Management

Manage suppliers.

Fields:

- Supplier code.
- Supplier name.
- Tax identification number.
- Address.
- Contact person.
- Email.
- Phone.
- Country.
- Currency.
- Payment terms.
- Status.

Support supplier creation, editing, deactivation, Excel import/export, search, document history and invoice statistics.

## 7.13. Reporting and Analytics

Provide reports:

1. Documents processed by day/month.
2. Invoices by supplier.
3. Invoice amount by supplier.
4. VAT summary.
5. Documents awaiting approval.
6. Processing failures.
7. Duplicate invoice report.
8. Three-way matching discrepancies.
9. OCR confidence statistics.
10. Processing cost.
11. User productivity.
12. Processing time statistics.

Support date filters, supplier filters, department filters, Excel export and PDF export where appropriate.

Use server-side pagination and aggregation for large datasets.

## 7.14. Notification System

Implement a centralized notification service.

Channels:
- In-app notifications.
- Email.

Design extension points for Telegram and other messaging channels.

Use Amazon SES for production email delivery.

Notification events:

- Upload completed.
- Processing completed.
- Processing failed.
- Validation failed.
- Duplicate detected.
- Approval requested.
- Approval completed.
- Rejection.
- Subscription limit approaching.
- Subscription expired.

Use asynchronous delivery.

Record delivery status and retry failures.

## 7.15. Subscription and Billing

DocFlow AI is a SaaS product.

Implement subscription management from the beginning.

Subscription plans:

**Free**
- Limited number of documents.
- Limited storage.
- Basic OCR.
- Basic dashboard.
- One user.

**Starter**
- Higher document limit.
- More storage.
- AI extraction.
- Multiple users.
- Basic workflows.

**Business**
- Three-way matching.
- Advanced validation.
- Approval workflows.
- Reporting.
- API access.
- Higher usage limits.

**Enterprise**
- Custom limits.
- Advanced permissions.
- Dedicated support.
- Custom integrations.
- Advanced retention policies.

Implement:

- Subscription plans.
- Tenant subscriptions.
- Subscription status.
- Start/end dates.
- Usage tracking.
- Document quotas.
- Storage quotas.
- AI usage.
- OCR usage.
- Usage warnings.
- Grace periods.
- Subscription history.

Initial payment implementation may support administrator-managed subscriptions and manual payment confirmation.

Design a payment provider abstraction for future integration with Vietnamese payment gateways.

Do not implement real payment processing using fake success responses.

---

# PART 8. DOCUMENT PROCESSING PIPELINE

## 8.1. Asynchronous Architecture

Document processing must not block the user's HTTP request.

Use:

- Amazon S3 for source files.
- Amazon SQS for processing queues.
- Background Worker for processing.
- Textract for OCR.
- Bedrock for AI extraction.
- SQL Server for metadata and results.

Example:

```text
User Upload
    |
    v
ASP.NET Core Web
    |
    v
S3 Storage
    |
    v
Create Document Record
    |
    v
SQS Queue
    |
    v
Worker
    |
    v
Amazon Textract
    |
    v
OCR Result
    |
    v
Amazon Bedrock
    |
    v
Structured Extraction
    |
    v
Validation Engine
    |
    v
Duplicate Detection
    |
    v
Three-Way Matching
    |
    v
Save Results
    |
    v
Notify User
```

## 8.2. Processing Status

Implement explicit processing states:

- Uploaded.
- Pending.
- Queued.
- OCR Processing.
- OCR Completed.
- AI Processing.
- Extraction Completed.
- Validating.
- Validation Completed.
- Review Required.
- Awaiting Approval.
- Approved.
- Rejected.
- Finalized.
- Failed.
- Cancelled.

Implement valid state transitions.

Do not allow arbitrary status changes from the frontend.

## 8.3. Reliability

Implement:

- Idempotent processing.
- Retry policies.
- Exponential backoff.
- Dead-letter queue.
- Job timeout.
- Processing lock.
- Duplicate message protection.
- Job status persistence.
- Error classification.
- Manual retry.
- Processing history.

Assume SQS provides at-least-once delivery.

Never assume a message is delivered exactly once.

Persist job state and use idempotency keys.

Do not hold SQL transactions open while calling AWS services.

Use an Outbox Pattern for reliable publication of internal business events to external queues.

## 8.4. Processing Cost Tracking

Record estimated and actual usage where available:

- OCR pages.
- OCR operations.
- AI input tokens.
- AI output tokens.
- Storage consumption.
- Processing duration.
- Provider.
- Model identifier.

Associate usage with TenantId and DocumentId.

This data will support subscription limits and future billing.

---

# PART 9. USER INTERFACE AND UX

## 9.1. Design Direction

Create a professional B2B SaaS dashboard.

Design characteristics:

- Modern.
- Clean.
- Minimalist.
- Professional.
- Information-dense but readable.
- Responsive.
- Desktop-first, mobile-compatible.

Use Bootstrap 5.

Use a consistent design system.

Avoid unnecessary animations and decorative elements.

Support Vietnamese as the default language.

Design the localization architecture for English.

Use appropriate Vietnamese number, date and currency formatting.

## 9.2. Main Layout

Sidebar:

```text
DocFlow AI
│
├── Dashboard
│
├── Documents
│   ├── All Documents
│   ├── Upload Documents
│   ├── Pending Review
│   ├── Processing Errors
│   └── Duplicates
│
├── Procurement
│   ├── Purchase Orders
│   ├── Goods Receipts
│   └── Three-Way Matching
│
├── Approvals
│   ├── My Approvals
│   ├── Pending Approvals
│   └── Approval History
│
├── Suppliers
│
├── Reports
│
├── Notifications
│
└── Settings
    ├── Company Profile
    ├── Users
    ├── Roles & Permissions
    ├── Workflow Configuration
    ├── Validation Rules
    ├── Subscription
    └── Audit Logs
```

System administration must be a separate area.

## 9.3. Required Pages

Implement all pages, including:

- Login.
- Registration.
- Forgot Password.
- Dashboard.
- Document List.
- Document Upload.
- Document Detail.
- OCR Review.
- Extraction Review.
- Duplicate Review.
- Purchase Order List.
- Purchase Order Detail.
- Goods Receipt List.
- Goods Receipt Detail.
- Three-Way Matching.
- Approval Inbox.
- Approval History.
- Supplier Management.
- Reports.
- User Management.
- Role Management.
- Company Settings.
- Subscription Management.
- Audit Logs.
- System Administration.

Every page must be connected to real application functionality.

## 9.4. User Experience

Implement:

- Loading indicators.
- Empty states.
- Error states.
- Confirmation dialogs.
- Success notifications.
- Validation messages.
- Pagination.
- Search.
- Sorting.
- Responsive tables.
- Accessible forms.

Avoid full-page reloads for simple interactions where AJAX improves usability.

Use clear status badges.

Do not display raw exception messages to end users.

---

# PART 10. AWS INFRASTRUCTURE

## 10.1. Deployment Architecture

Use AWS as the production hosting platform.

Recommended architecture:

```text
Users
  |
  v
Route 53
  |
  v
CloudFront
  |
  v
AWS WAF
  |
  v
Application Load Balancer
  |
  v
ECS Fargate
  |
  +---------------------+
  |                     |
  v                     v
Web Application       Worker
  |                     |
  +----------+----------+
             |
             v
       AWS Services
             |
    +--------+--------+
    |        |        |
    v        v        v
   RDS      S3       SQS
    |                 |
    |                 v
    |              Worker
    |
    +---- Textract
    |
    +---- Bedrock

Other services:
    SES
    CloudWatch
    Secrets Manager
    KMS
    EventBridge
```

## 10.2. Required AWS Services

### Amazon ECS Fargate
Run Web and Worker containers. Support independent scaling.

### Amazon RDS for SQL Server
Use as the primary relational database. Support backups, encryption and monitoring. Keep database private inside the VPC.

### Amazon S3
Store original and processed documents. Use private access and encryption.

### Amazon SQS
Manage asynchronous processing. Create separate queues where justified:
- DocumentUploadQueue.
- OCRProcessingQueue.
- AIExtractionQueue.
- NotificationQueue.

Configure dead-letter queues.

### Amazon Textract
Perform OCR and document analysis.

### Amazon Bedrock
Perform structured extraction and AI-assisted analysis. Use configurable models and model identifiers.

### Amazon SES
Send transactional email.

### Amazon CloudWatch
Monitor application logs, worker logs, processing errors, queue depth, processing duration, ECS health and RDS metrics.

### AWS Secrets Manager
Store database credentials, API secrets and external service credentials.

### AWS KMS
Manage encryption keys where appropriate.

### Amazon EventBridge
Schedule recurring jobs and system maintenance.

## 10.3. Infrastructure as Code

Use Terraform.

Create reusable modules for:

- VPC.
- Networking.
- Security Groups.
- ECS.
- ALB.
- RDS.
- S3.
- SQS.
- IAM.
- CloudWatch.
- Secrets Manager.

Do not put AWS account IDs, passwords or access keys directly in Terraform source code.

Use least-privilege IAM policies.

## 10.4. Cost Optimization

The application must be designed to avoid unnecessary AWS spending.

Requirements:

- Configure S3 lifecycle policies.
- Configure SQS visibility timeout appropriately.
- Scale ECS Workers based on queue depth.
- Avoid unnecessarily large ECS tasks.
- Monitor Textract and Bedrock usage.
- Configure CloudWatch log retention.
- Configure AWS Budgets and billing alerts.
- Avoid unnecessary NAT Gateway usage.
- Provide a cost estimation document.

Do not assume all AWS services are included in free-tier usage.

Do not deploy expensive infrastructure automatically without explicit cloud deployment credentials and authorization.

---

# PART 11. SECURITY

Security is a first-class requirement.

Implement:

1. Tenant isolation.
2. RBAC and permission policies.
3. Secure password hashing.
4. CSRF protection.
5. XSS protection.
6. SQL injection prevention.
7. Input validation.
8. Secure file uploads.
9. Private S3 storage.
10. Encryption in transit.
11. Encryption at rest.
12. Secrets management.
13. Audit logging.
14. Rate limiting.
15. Login protection.
16. Session security.
17. Secure HTTP headers.
18. API authorization.
19. Background job authorization context.
20. Data retention and deletion policies.

Implement an audit log for important actions:

- Login.
- Logout.
- Upload.
- Download.
- Delete.
- Data correction.
- Approval.
- Rejection.
- User management.
- Role changes.
- Subscription changes.
- Configuration changes.

Audit records should contain:

- TenantId.
- UserId.
- Action.
- Entity type.
- Entity ID.
- Timestamp.
- IP address where available.
- Relevant change details.

Prevent unauthorized modification or deletion of audit records.

Do not store passwords, access tokens or sensitive secrets in audit logs.

For AI processing, do not send tenant data to an AI provider without the configured provider and data-processing policies being satisfied.

Document data retention, regional storage and applicable privacy obligations, including Vietnam's personal data protection requirements.

Do not claim legal or regulatory compliance without an appropriate assessment.

---

# PART 12. API DESIGN

Create versioned APIs.

Base path:

```text
/api/v1/
```

Initial API groups:

```text
/api/v1/auth
/api/v1/tenants
/api/v1/users
/api/v1/documents
/api/v1/ocr
/api/v1/extractions
/api/v1/validation
/api/v1/purchase-orders
/api/v1/goods-receipts
/api/v1/matching
/api/v1/approvals
/api/v1/suppliers
/api/v1/reports
/api/v1/subscriptions
/api/v1/notifications
```

Use:

- REST conventions.
- DTOs.
- Pagination.
- Filtering.
- Sorting.
- Validation.
- Consistent error responses.
- Idempotency for operations where necessary.

Implement Swagger/OpenAPI.

Do not expose internal entity models directly through APIs.

---

# PART 13. DATABASE DESIGN

Design a normalized relational schema.

Suggested main entities:

## Identity and tenancy
- Tenants.
- TenantSettings.
- ApplicationUsers.
- TenantUsers.
- Roles.
- Permissions.
- UserRoles.
- RolePermissions.

## Documents
- Documents.
- DocumentFiles.
- DocumentPages.
- DocumentTypes.
- DocumentMetadata.
- DocumentTags.
- DocumentVersions.
- DocumentProcessingJobs.
- DocumentProcessingLogs.

## OCR and AI
- OcrResults.
- OcrBlocks.
- ExtractionResults.
- ExtractedFields.
- ExtractionLineItems.
- AiUsageRecords.
- ProcessingProviderLogs.

## Validation
- ValidationRules.
- ValidationResults.
- ValidationIssues.
- DuplicateDetectionResults.

## Procurement
- Suppliers.
- PurchaseOrders.
- PurchaseOrderItems.
- GoodsReceipts.
- GoodsReceiptItems.
- MatchingSessions.
- MatchingResults.
- MatchingDiscrepancies.

## Workflow
- WorkflowDefinitions.
- WorkflowSteps.
- WorkflowInstances.
- ApprovalRequests.
- ApprovalActions.
- ApprovalDelegations.

## SaaS
- SubscriptionPlans.
- TenantSubscriptions.
- UsageRecords.
- StorageUsage.
- BillingRecords.

## Supporting
- Notifications.
- NotificationDeliveries.
- AuditLogs.
- SystemSettings.
- OutboxMessages.

All tenant-owned entities must have TenantId.

Use:
- Unique constraints.
- Foreign keys.
- Appropriate indexes.
- Check constraints where useful.
- Concurrency tokens.
- UTC timestamps.

Use `decimal` for financial values.

Use `Guid` identifiers where appropriate.

Use soft deletion only where business and retention rules justify it.

Create ER diagrams and database documentation.

---

# PART 14. PERFORMANCE AND SCALABILITY

Design for gradual growth.

Initial target:

- 100 tenants.
- 1,000 registered users.
- 100 concurrent active users.
- 10,000 documents per month.
- Support documents with multiple pages.
- Support batch uploads.

These are initial engineering targets, not guaranteed infrastructure capacity.

Requirements:

- Asynchronous processing.
- Efficient EF Core queries.
- Avoid N+1 queries.
- Server-side pagination.
- Proper indexes.
- Background job isolation.
- File streaming.
- Bounded worker concurrency.
- Configurable queue consumers.
- Database connection pooling.
- Structured logging.

Avoid loading entire documents into application memory unnecessarily.

Provide load testing scripts and performance reports.

---

# PART 15. TESTING

Implement automated tests.

## Unit Tests

Test:
- Domain rules.
- Financial calculations.
- Validation engine.
- Duplicate detection.
- Matching engine.
- Workflow transitions.
- Permission evaluation.
- Subscription limits.

## Integration Tests

Test:
- Database operations.
- EF Core migrations.
- Tenant isolation.
- Authentication.
- Authorization.
- S3 storage abstraction.
- Queue processing.
- OCR provider integration.
- AI extraction integration.

Use disposable test databases or isolated test containers.

Never run destructive integration tests against the user's existing development databases.

## End-to-End Tests

Test complete workflows:

1. Register company.
2. Create users.
3. Upload invoice.
4. Process OCR.
5. Extract information.
6. Validate information.
7. Detect duplicates.
8. Review document.
9. Create purchase order.
10. Create goods receipt.
11. Run three-way matching.
12. Submit approval.
13. Approve invoice.
14. Export results.

## Security Tests

Test:
- Cross-tenant access.
- Unauthorized downloads.
- Unauthorized approvals.
- IDOR vulnerabilities.
- CSRF.
- XSS.
- File upload validation.
- Permission escalation.

## Database Initialization Tests

Mandatory scenarios:

**Scenario A: Database does not exist**
- Start application.
- Create only DocFlowAI_Dev.
- Apply migrations.
- Seed initial data.
- Start successfully.

**Scenario B: Database already exists**
- Start application.
- Do not recreate database.
- Preserve existing data.
- Apply pending DocFlow AI migrations only.

**Scenario C: Other databases exist**
- Create DocFlowAI_Dev.
- Verify all unrelated databases remain unchanged.

**Scenario D: Invalid connection string**
- Fail safely.
- Display a useful diagnostic.
- Do not create or modify any unrelated database.

**Scenario E: Restart application**
- No duplicate seed data.
- No data loss.
- No destructive initialization.

**Scenario F: Existing unrelated database**
- Refuse to initialize it if it lacks the expected DocFlow AI identity.
- Explain the issue clearly.

---

# PART 16. DEVELOPMENT AND LOCAL EXECUTION

The project must run locally without requiring AWS credentials.

Provide development implementations for external services.

Configuration example:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=DocFlowAI_Dev;Trusted_Connection=True;TrustServerCertificate=True"
  },
  "Database": {
    "AutoCreateDatabase": true,
    "AutoApplyMigrations": true,
    "SeedInitialData": true
  },
  "Storage": {
    "Provider": "Local"
  },
  "Ocr": {
    "Provider": "Development"
  },
  "Ai": {
    "Provider": "RuleBased"
  },
  "Queue": {
    "Provider": "Development"
  }
}
```

Implement local adapters that provide useful functionality:

- Local file storage.
- Development OCR provider.
- Rule-based extraction provider.
- Development background queue.

The development providers must be clearly identified and must not pretend to provide actual Textract or Bedrock capabilities.

The local application must support uploading a real PDF or image, processing it through available local implementations and saving the result in SQL Server.

For XML invoices, implement deterministic XML parsing rather than relying exclusively on OCR or AI.

For PDF and image files, implement an actual local extraction path where possible, and clearly report unsupported capabilities.

Provide a sample dataset that can be imported into a demo tenant.

Do not automatically seed fake production business records.

---

# PART 17. AWS PRODUCTION DEPLOYMENT

Create:

- Dockerfile for Web.
- Dockerfile for Worker.
- Docker Compose for local development.
- Terraform infrastructure.
- GitHub Actions CI/CD.
- Database migration deployment task.
- AWS deployment documentation.

Support environments:

- Development.
- Staging.
- Production.

Use separate AWS resources and secrets per environment.

Deployment pipeline:

```text
Git Push
   |
   v
GitHub Actions
   |
   v
Build
   |
   v
Unit Tests
   |
   v
Integration Tests
   |
   v
Docker Build
   |
   v
Push to ECR
   |
   v
Run Database Migrations
   |
   v
Deploy ECS Services
   |
   v
Health Checks
   |
   v
Deployment Verification
```

Use rolling deployment where appropriate.

Document rollback procedures.

Do not automatically deploy to a real AWS account without the necessary credentials and explicit deployment authorization.

---

# PART 18. DOCUMENTATION AND AGENT MEMORY

Maintain the following project documents:

```text
docs/
    Product/
        Product-Specification.md
        MVP-Scope.md
        Business-Rules.md

    Architecture/
        System-Architecture.md
        Module-Architecture.md
        ADR/

    Database/
        Database-Design.md
        Database-Initialization.md
        Migration-Strategy.md

    AWS/
        AWS-Architecture.md
        AWS-Cost-Estimation.md
        AWS-Security.md

    API/
        API-Reference.md

    Security/
        Security-Architecture.md
        Threat-Model.md

    Deployment/
        Local-Setup.md
        AWS-Deployment.md
        Rollback-Procedure.md

    Testing/
        Test-Plan.md
        Test-Results.md
```

Maintain:

```text
.agent-memory/
    PROJECT-STATUS.md
    DEVELOPMENT-LOG.md
    NEXT-TASK.md
```

Rules:

- Update PROJECT-STATUS.md after meaningful milestones.
- Record completed work in DEVELOPMENT-LOG.md.
- Keep NEXT-TASK.md synchronized with actual implementation status.
- Record architecture changes in ADRs.
- Do not claim a feature is complete until it has been implemented and tested.
- Keep documentation consistent with the code.

---

# PART 19. MVP DELIVERY PRIORITIES

Although the architecture must support all specified modules, implement the product in controlled increments.

## Phase 1 – Working SaaS Foundation

Must deliver:

- Solution structure.
- Database initialization.
- EF Core migrations.
- Authentication.
- Multi-tenancy.
- Company management.
- User and role management.
- Dashboard.
- Local file storage.
- AWS storage abstraction.
- Audit logging.

Acceptance: A user can register, create a company, invite users and access an isolated tenant.

## Phase 2 – Document Processing

Must deliver:

- Document upload.
- Batch upload.
- Document list.
- Document detail.
- PDF/image preview.
- Local storage.
- S3 storage.
- Processing queue.
- Background Worker.
- OCR provider abstraction.
- Local OCR implementation.
- Textract integration.
- XML parsing.

Acceptance: A user can upload an actual invoice, process it, save OCR results and view extracted information.

## Phase 3 – AI Extraction and Validation

Must deliver:

- Structured extraction.
- Bedrock integration.
- Rule-based extraction.
- Confidence scores.
- Field review.
- Financial validation.
- Duplicate detection.
- Manual correction.
- Audit history.

Acceptance: The system can extract and validate invoice information and allow users to correct errors.

## Phase 4 – Procurement and Reconciliation

Must deliver:

- Supplier management.
- Purchase orders.
- Goods receipts.
- Three-way matching.
- Discrepancy management.
- Matching reports.

Acceptance: A user can compare an invoice against a purchase order and goods receipt and identify discrepancies.

## Phase 5 – Approval and Reporting

Must deliver:

- Configurable approval workflow.
- Approval inbox.
- Approval history.
- Notifications.
- Reports.
- Excel export.
- Usage tracking.

Acceptance: A complete document can be reviewed, approved, finalized and exported.

## Phase 6 – SaaS and Production Readiness

Must deliver:

- Subscription plans.
- Tenant usage limits.
- Billing foundation.
- AWS production deployment.
- Terraform.
- CI/CD.
- Monitoring.
- Security tests.
- Load tests.
- Deployment documentation.

Acceptance: The product can be deployed to AWS and onboard independent customers.

---

# PART 20. DEFINITION OF DONE

The project is not considered complete merely because the solution compiles.

All the following must be satisfied.

## Functional

- All MVP modules implemented.
- No placeholder business logic.
- No non-functional buttons.
- CRUD operations persist correctly.
- Tenant isolation verified.
- Document pipeline works end-to-end.
- Approval workflow works.
- Reporting uses actual data.
- Local development mode works without AWS credentials.

## Database

- Automatic database creation works.
- Existing LocalDB databases remain untouched.
- EF Core migrations work.
- Seed operations are idempotent.
- Database identity validation works.
- No destructive initialization.

## AWS

- Terraform files created.
- Docker images build.
- S3 integration implemented.
- SQS integration implemented.
- Textract integration implemented.
- Bedrock integration implemented.
- SES integration implemented.
- CloudWatch monitoring configured.
- Secrets managed securely.

Where real AWS credentials are unavailable, provider integrations and infrastructure must still be implemented and compile successfully, with live tests explicitly marked as not executed.

## Quality

- Solution builds successfully.
- Unit tests pass.
- Integration tests pass.
- Critical end-to-end tests pass.
- Security tests cover tenant isolation.
- No known critical security vulnerabilities.
- No secrets committed to source control.

## Documentation

- Complete README.
- Local setup instructions.
- Database setup instructions.
- AWS deployment instructions.
- Architecture documentation.
- API documentation.
- Test results.
- Known limitations.

---

# PART 21. FINAL DELIVERY REQUIREMENTS

At the end of the project, provide a final implementation report containing:

1. Product overview.
2. Implemented modules.
3. Architecture overview.
4. Solution structure.
5. Database schema.
6. Database initialization behavior.
7. AWS services and integrations.
8. Local execution instructions.
9. AWS deployment instructions.
10. Test execution results.
11. Security assessment.
12. Known limitations.
13. Required AWS credentials and configuration.
14. Production readiness assessment.
15. Remaining work, if any.

The final report must clearly distinguish:

- Implemented and tested.
- Implemented but not tested against live AWS.
- Partially implemented.
- Not implemented.

Do not mark untested functionality as completed.

---

# FINAL DIRECTIVE TO THE AI AGENT

Build DocFlow AI as a real, usable, commercially oriented SaaS product.

You are not being asked to create a tutorial, a mockup, a proof of concept or a collection of sample pages.

You are being asked to deliver an integrated software product with:

- A professional user interface.
- A complete backend.
- A well-designed SQL Server database.
- Secure Multi-Tenant architecture.
- Real document processing workflows.
- OCR and AI integration.
- Procurement reconciliation.
- Approval management.
- AWS cloud infrastructure.
- Automated tests.
- Deployment documentation.

Make decisions autonomously within this specification.

When encountering unavailable AWS credentials, implement the complete provider integration and continue development using local adapters.

Do not stop to ask the user for routine decisions.

Do not sacrifice data integrity or security to speed up implementation.

**The ultimate goal is to deliver a working DocFlow AI SaaS application that can be run locally, tested end-to-end, deployed to AWS and subsequently offered to paying business customers.**
