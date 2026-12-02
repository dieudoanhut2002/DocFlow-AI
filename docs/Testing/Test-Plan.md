# DocFlow AI — Test Plan

## 1. Automated Test Projects
1. **`DocFlowAI.UnitTests`**: Domain state machine (`DocumentStateMachine`), Vietnam Mod-11 MST validation (`VietnameseTaxCodeValidator`), decimal financial arithmetic (`FinancialCalculator`), file signature magic-byte & XSS XML rejection (`FileSignatureValidator`), deterministic XML invoice parsing (`VietnameseInvoiceXmlParser`), and local OCR + rule-based extraction.
2. **`DocFlowAI.ArchitectureTests`**: Enforces Clean Architecture layer boundaries (`Shared`, `Domain`, `Application`, `Infrastructure`, `Web`) and guarantees all `ITenantEntity` implementations define `TenantId`.
3. **`DocFlowAI.IntegrationTests`**:
   - **Database Initialization & LocalDB Safety (Scenarios A–F):** Disposable test databases (`DocFlowAI_Test_<guid>`) verifying auto-creation, existing DocFlow DB preservation, zero impact on unrelated LocalDB databases, invalid connection string rejection, idempotent restarts, and `SAFETY STOP` refusal on unrelated non-empty databases.
   - **Business Pipeline:** Multi-tenant isolation, XML OCR/extraction, financial validation, multi-signal duplicate detection, three-way matching mismatch & override, and approval workflow blocking/submission.
4. **`DocFlowAI.EndToEndTests`**: Full HTTP integration via `WebApplicationFactory<Program>` testing security headers, unauthenticated API rejection (`401`), company registration, JWT login, file upload security (`400` on spoofed PDF, `201` on valid XML), supplier/PO creation, and cross-tenant IDOR prevention (`404`).

## 2. Load & Concurrency Scripts
- `scripts/load-test.ps1` — PowerShell parallel HTTP smoke test
- `scripts/k6-load-test.js` — k6 staged load test (`p(95) < 500ms`)
