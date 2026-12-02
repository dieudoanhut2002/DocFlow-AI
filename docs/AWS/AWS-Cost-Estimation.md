# DocFlow AI — AWS Cost Estimation (Monthly Baseline)

*Note: Estimates for `ap-southeast-1` (Singapore) assuming ~10,000 documents/month, 100 tenants.*

| Service | Configuration | Est. Monthly Cost (USD) |
|---|---|---|
| ECS Fargate (Web) | 1-2 tasks, 0.5 vCPU / 1 GB | ~$18 - $36 |
| ECS Fargate (Worker) | 1 task baseline, SQS autoscaled | ~$18 |
| RDS SQL Server Express | `db.t3.small` (20 GB GP2) | ~$30 - $45 |
| NAT Gateway + ALB | 1 ALB + 1 NAT Gateway | ~$55 |
| Amazon S3 | ~20 GB + IA/Glacier lifecycle | ~$1 - $3 |
| Amazon SQS & SES | ~40k requests / 5k emails | ~$1 |
| Amazon Textract | ~15,000 pages (`AnalyzeExpense` / `DetectText`) | ~$22 - $150 (depending on API mix) |
| Amazon Bedrock | Claude 3.5 Sonnet (text extraction, XML skipped!) | ~$20 - $60 |
| CloudWatch | 30-90 day log retention + alarms | ~$5 |
| **Estimated Total** | | **~$170 - $370 / month** |

## Cost Controls Implemented
- Deterministic XML parsing skips both Textract and Bedrock for Vietnamese e-invoice XMLs.
- S3 lifecycle transitions objects to `STANDARD_IA` (90 days) and `GLACIER` (365 days).
- CloudWatch log retention configured (`30`–`90` days) and AWS Budgets 80% threshold alert configured in Terraform.
