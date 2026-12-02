# DocFlow AI — Security Architecture

## 1. Authentication & Session Security
- **MVC:** ASP.NET Core Identity with `HttpOnly`, `SameSite=Lax`, and environment-aware `Secure` cookies (`DocFlowAI.Auth`), account lockout (5 failed attempts → 15 min lockout), and login audit logging (`LoginAudits`).
- **REST API (`/api/v1/*`):** JWT Bearer (`JwtBearerDefaults.AuthenticationScheme`) + Cookie authentication, signed with HMAC-SHA256 via configurable `Jwt:SigningKey` (stored in AWS Secrets Manager in production).
- **CSRF:** Anti-forgery tokens (`[ValidateAntiForgeryToken]`, `RequestVerificationToken` header for AJAX uploads).

## 2. Multi-Tenant Isolation & Authorization
- `TenantContext` resolves `CurrentTenantId` exclusively from authenticated `tenant_id` claims verified against active `TenantUsers` database memberships.
- EF Core global query filters automatically restrict all `ITenantEntity` queries by `TenantId`.
- Services explicitly filter by `TenantId` and validate prefix paths (`tenants/{tenantId}/...`) on `LocalFileStorageService` and `S3FileStorageService` to block path traversal and IDOR.
- Permission-based authorization (`PermissionPolicyProvider` + `PermissionHandler`) enforces granular `Permissions.*` policies on every MVC and API endpoint.

## 3. Upload & Input Security
- `FileSignatureValidator` validates file extensions, MIME types, and binary magic bytes (`%PDF`, PNG, JPEG, TIFF, ZIP/Office, XML) and blocks `<script>` / HTML disguised as XML.
- Global exception middleware prevents stack trace leakage to clients.
- Security headers (`X-Content-Type-Options: nosniff`, `X-Frame-Options: SAMEORIGIN`, `Referrer-Policy`, `Permissions-Policy`) and ASP.NET Core Rate Limiting (`auth` & `api` policies) protect public endpoints.
