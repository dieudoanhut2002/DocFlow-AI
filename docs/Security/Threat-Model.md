# DocFlow AI — Threat Model (STRIDE Summary)

| Threat Category | Attack Vector | Mitigations Implemented |
|---|---|---|
| **Spoofing** | Brute-force login / forged tenant header | Identity lockout, LoginAudits, Rate limiting (`auth`), `TenantContext` ignores untrusted client headers |
| **Tampering** | Malicious file upload (EXE renamed `.pdf`, XSS XML); tampering extracted totals | `FileSignatureValidator` magic-byte checks, SHA-256 hashing, `AuditLogs` on all field corrections, `RowVersion` concurrency |
| **Repudiation** | Unrecorded invoice approval or manual edit | Immutable `AuditLogs`, `ApprovalActions`, `OriginalExtractedValue` preserved on `ExtractedField` |
| **Information Disclosure** | Cross-tenant IDOR, S3 public exposure, exception stack trace | Global EF tenant filters + explicit `TenantId` checks, private S3 buckets + AES256 + pre-signed URLs, `GlobalExceptionMiddleware` |
| **Denial of Service** | Oversized batch uploads, API flooding | Configurable `MaxUploadFileSizeMb` & `MaxFilesPerBatch`, Subscription quotas, Rate limiting (`api`), bounded worker concurrency |
| **Elevation of Privilege** | Role tampering or accessing Admin area | Permission-based `[Authorize(Policy = ...)]`, `SystemAdminAccess` separation, `TenantOwner` / `SystemAdmin` role protection |
