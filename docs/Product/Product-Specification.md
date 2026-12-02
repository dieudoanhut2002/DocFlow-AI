# DocFlow AI — Product Specification

**Version:** 1.0.0  
**Product Type:** Multi-Tenant B2B SaaS  
**Initial Market:** Vietnam  
**Architecture:** Modular Monolith (.NET 10 LTS, ASP.NET Core MVC + Razor, SQL Server, AWS)

## 1. Vision
DocFlow AI automates the end-to-end business document lifecycle:
**Receive → Store → Recognize → Extract → Normalize → Validate → Reconcile → Approve → Export → Audit**

## 2. Target Customers
- Small and medium-sized enterprises (SMEs)
- Accounting and bookkeeping firms
- Import/export, wholesale, logistics, retail, and procurement teams

## 3. Core Capabilities
1. **Multi-Tenant Organization & RBAC:** Shared database + shared schema with `TenantId` isolation, role-permission matrix (`TenantOwner`, `TenantAdmin`, `Accountant`, `ProcurementManager`, `DocumentOperator`, `Approver`, `Auditor`, `ReadOnly`), and invitation onboarding.
2. **Document Management:** Secure multi-format upload (PDF, PNG, JPG/JPEG, TIFF, XML, XLSX, DOCX), magic-byte validation, SHA-256 checksums, two-panel review UI with OCR geometry overlay, and audit trails.
3. **OCR & AI Extraction:** Amazon Textract & Amazon Bedrock integrations for production, plus Local Development OCR (`PdfPig` PDF extraction, deterministic Vietnamese e-invoice XML parsing) and Rule-Based Extraction for offline/local execution.
4. **Validation & Duplicate Detection:** Configurable validation rules (required fields, financial math with tolerances, Vietnamese MST validation) and multi-signal duplicate detection.
5. **Procurement & Three-Way Matching:** Suppliers, Purchase Orders, Goods Receipts, and automated 3-way matching with discrepancy detection.
6. **Configurable Approval Workflows & Notifications:** Multi-level sequential approval, delegation, rejection/return, in-app + email (SES/local) notifications.
7. **Reporting, Analytics & SaaS Billing:** 12 operational/financial reports, Excel/PDF exports, subscription tiers (`Free`, `Starter`, `Business`, `Enterprise`), usage metering, and quota enforcement.
