# ADR-0003: Multi-Tenancy & Permission-Based Authorization

- **Status:** Accepted
- **Date:** 2026-12-02

## Context
DocFlow AI is a multi-tenant B2B SaaS serving independent companies in a shared database/schema. Users may belong to one or more tenants with distinct roles.

## Decision
1. Every tenant-owned entity implements `ITenantEntity` (`TenantId`).
2. `ITenantContext` resolves the active `TenantId` strictly from authenticated user claims (`tenant_id`) validated against active `TenantUsers` membership in the database—never trusting arbitrary client headers/query strings without membership verification.
3. EF Core global query filters automatically scope tenant queries to `ITenantContext.CurrentTenantId`, supplemented by explicit ownership validation on writes, file downloads, and background jobs.
4. Authorization uses permission policies (`Permissions.*`) mapped to tenant roles (`TenantOwner`, `TenantAdmin`, `Accountant`, `ProcurementManager`, `DocumentOperator`, `Approver`, `Auditor`, `ReadOnly`) rather than scattered role-name checks.
