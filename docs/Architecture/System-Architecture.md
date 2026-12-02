# DocFlow AI — System Architecture

## 1. Architectural Style
DocFlow AI uses a **Modular Monolith** with **Clean Architecture** principles on **.NET 10 LTS**.

```text
DocFlowAI.Web (MVC + Razor + REST API v1)       DocFlowAI.Worker (BackgroundService)
                 \                                     /
                  v                                   v
                   DocFlowAI.Infrastructure (EF Core 10, AWS SDK, Local Adapters)
                                     |
                                     v
                   DocFlowAI.Application (Use Cases, DTOs, Validators, Interfaces)
                                     |
                                     v
                   DocFlowAI.Domain (Entities, Value Objects, Enums, Rules, Events)
                                     |
                                     v
                   DocFlowAI.Shared (Cross-cutting primitives, Result, Constants)
```

## 2. Key Architectural Decisions
- **Clean Dependency Flow:** `Domain` has zero dependencies on EF Core, ASP.NET Core, or AWS SDK.
- **Shared Application & Infrastructure:** Both `DocFlowAI.Web` and `DocFlowAI.Worker` share `Application` and `Infrastructure`.
- **Asynchronous Processing via Outbox + Queue:** File uploads store the binary first, persist metadata + an `OutboxMessage` inside a single DB transaction, and dispatch to SQS (or Local Development Queue) asynchronously without holding SQL transactions open during AWS calls.
- **Provider Abstractions:** Storage (`IFileStorageService`), OCR (`IOcrService`), AI (`IAiExtractionService`), Queue (`IProcessingQueueService`), Email (`IEmailService`), and Payment (`IPaymentGateway`) allow seamless switching between Local Development adapters and AWS production services.
