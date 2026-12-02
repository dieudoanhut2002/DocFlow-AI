# DocFlow AI — Module Architecture

## Logical Modules inside the Modular Monolith

1. **Identity & Multi-Tenancy (`Tenancy`, `Identity`)**
   - `Tenants`, `TenantSettings`, `ApplicationUsers`, `TenantUsers`, `Roles`, `Permissions`, `RolePermissions`, `UserInvitations`, `LoginAudits`.
   - Centralized `ITenantContext` and permission-based authorization policies.
2. **Document Management & Storage (`Documents`, `Storage`)**
   - `Documents`, `DocumentFiles`, `DocumentPages`, `DocumentTypes`, `DocumentMetadata`, `DocumentTags`, `DocumentVersions`, `DocumentProcessingJobs`, `DocumentProcessingLogs`.
   - `LocalFileStorageService` and `S3FileStorageService`.
3. **OCR & AI Processing Pipeline (`Ocr`, `Extraction`, `Worker`)**
   - `OcrResults`, `OcrBlocks`, `ExtractionResults`, `ExtractedFields`, `ExtractionLineItems`, `AiUsageRecords`, `ProcessingProviderLogs`.
   - `LocalDevelopmentOcrService` (PdfPig + XML parser), `AmazonTextractOcrService`, `RuleBasedExtractionService`, `AmazonBedrockExtractionService`.
4. **Validation & Duplicate Detection (`Validation`, `Duplicates`)**
   - `ValidationRules`, `ValidationResults`, `ValidationIssues`, `DuplicateDetectionResults`.
5. **Procurement & Reconciliation (`Procurement`, `Matching`)**
   - `Suppliers`, `PurchaseOrders`, `PurchaseOrderItems`, `GoodsReceipts`, `GoodsReceiptItems`, `MatchingSessions`, `MatchingResults`, `MatchingDiscrepancies`.
6. **Workflow & Approval (`Workflow`)**
   - `WorkflowDefinitions`, `WorkflowSteps`, `WorkflowInstances`, `ApprovalRequests`, `ApprovalActions`, `ApprovalDelegations`.
7. **Notifications & Reporting (`Notifications`, `Reports`)**
   - `Notifications`, `NotificationDeliveries`, `IEmailService` (`LocalDevelopmentEmailService` + `SesEmailService`), `INotificationChannel`.
8. **SaaS Subscriptions & Governance (`Subscriptions`, `Audit`)**
   - `SubscriptionPlans`, `TenantSubscriptions`, `UsageRecords`, `StorageUsage`, `BillingRecords`, `AuditLogs`, `SystemSettings`, `OutboxMessages`.
