# ADR-0004: Provider Abstractions for Local Development & AWS

- **Status:** Accepted
- **Date:** 2026-12-02

## Context
Local developers and CI environments may lack AWS credentials, while production runs on AWS (S3, SQS, Textract, Bedrock, SES, Secrets Manager, CloudWatch).

## Decision
Define clean interfaces in `DocFlowAI.Application` (`IFileStorageService`, `IOcrService`, `IAiExtractionService`, `IProcessingQueueService`, `IEmailService`, `IPaymentGateway`) with configuration-driven DI registration:
- `Local` / `Development` / `RuleBased` providers for zero-credential local development (`LocalFileStorageService`, `LocalDevelopmentOcrService` using PdfPig + XML parser, `RuleBasedExtractionService`, `DevelopmentQueueService`, `LocalDevelopmentEmailService`).
- `AWS` providers (`S3FileStorageService`, `AmazonTextractOcrService`, `AmazonBedrockExtractionService`, `SqsProcessingQueueService`, `SesEmailService`).

## Consequences
- Full end-to-end local execution and automated testing without AWS costs or credentials.
- Clean switching to AWS in staging/production via configuration.
