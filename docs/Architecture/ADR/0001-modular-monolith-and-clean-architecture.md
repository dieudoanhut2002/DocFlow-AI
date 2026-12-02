# ADR-0001: Modular Monolith & Clean Architecture

- **Status:** Accepted
- **Date:** 2026-12-02

## Context
DocFlow AI requires rapid delivery across multiple business modules (Documents, OCR/AI, Validation, Procurement, Matching, Workflow, Notifications, Reporting, Subscriptions) while preserving clean boundaries for future service extraction.

## Decision
Implement a Modular Monolith on ASP.NET Core .NET 10 LTS with Clean Architecture layers (`Shared`, `Domain`, `Application`, `Infrastructure`, `Web`, `Worker`). `Domain` has zero framework dependencies; `Web` and `Worker` share `Application` and `Infrastructure`.

## Consequences
- Single deployable solution with low operational complexity.
- Strict dependency direction enforced by `DocFlowAI.ArchitectureTests`.
- Background worker can scale independently in ECS Fargate.
