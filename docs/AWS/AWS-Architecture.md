# DocFlow AI — AWS Production Architecture

## 1. Topology
`Route 53 -> CloudFront -> AWS WAF -> ALB -> ECS Fargate (Web & Worker)`
- **Data & Storage:** Amazon RDS for SQL Server (private VPC subnets, KMS encrypted), Amazon S3 (private bucket, AES-256, versioning, lifecycle IA/Glacier).
- **Async Pipeline:** Amazon SQS (`document-upload`, `ocr-processing`, `ai-extraction`, `notification` + DLQs).
- **OCR & AI:** Amazon Textract (`DetectDocumentText`, `AnalyzeDocument`, `AnalyzeExpense`) + Amazon Bedrock (`ConverseAsync` with configurable model ID).
- **Email & Ops:** Amazon SES, AWS Secrets Manager, CloudWatch Logs/Alarms, AWS Budgets, EventBridge.

## 2. Environment Separation
All Terraform modules live in `infrastructure/terraform/modules/` (`vpc`, `security_groups`, `s3`, `sqs`, `secrets_manager`, `rds`, `iam`, `alb`, `ecs`, `cloudwatch`), parameterized via `environment` (`dev`, `staging`, `prod`).
