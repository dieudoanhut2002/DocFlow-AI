# DocFlow AI — Database Design

## 1. Overview
- **DBMS:** Microsoft SQL Server (LocalDB `(localdb)\MSSQLLocalDB` / `DocFlowAI_Dev` locally; Amazon RDS for SQL Server in AWS).
- **ORM:** Entity Framework Core 10 (`DocFlowDbContext`).
- **Tenancy Model:** Shared database, shared schema with mandatory `TenantId` column on all tenant-owned entities (`ITenantEntity`), backed by EF Core global query filters and explicit service-layer ownership checks.

## 2. Core Entity Groups & ER Overview

```mermaid
erDiagram
    Tenant ||--o{ TenantUser : has
    Tenant ||--o{ Document : owns
    Tenant ||--o{ Supplier : owns
    Tenant ||--o{ PurchaseOrder : owns
    Document ||--o{ DocumentFile : contains
    Document ||--o{ OcrResult : produces
    Document ||--o{ ExtractionResult : produces
    Document ||--o{ ValidationResult : checked_by
    Document ||--o{ DuplicateDetectionResult : compared_in
    PurchaseOrder ||--o{ PurchaseOrderItem : lines
    PurchaseOrder ||--o{ GoodsReceipt : receives
    Document ||--o{ MatchingSession : reconciled_with
    Document ||--o{ WorkflowInstance : routed_through
    WorkflowInstance ||--o{ ApprovalRequest : steps
```

## 3. Financial Precision & Concurrency
- Unit prices & quantities: `decimal(18, 4)`
- Monetary totals, taxes, discounts: `decimal(18, 2)`
- Confidence scores & rates: `decimal(8, 4)`
- Processing cost (USD): `decimal(18, 6)`
- Concurrency tokens: `RowVersion` (`rowversion` / `IsRowVersion()`) on `BaseEntity`.
- Timestamps: UTC (`CreatedAtUtc`, `UpdatedAtUtc`, etc.).
