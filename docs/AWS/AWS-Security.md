# DocFlow AI — AWS Security Controls

- **Private S3 Buckets:** `aws_s3_bucket_public_access_block` enforces all 4 public-access block settings; access occurs via IAM Task Role or short-lived pre-signed URLs after tenant ownership verification.
- **Private RDS:** RDS SQL Server sits in private subnets with security group ingress restricted exclusively to the ECS security group on port `1433`.
- **Secrets Management:** Database password and JWT signing key are generated and stored in AWS Secrets Manager (`modules/secrets_manager`) — never committed to source control or Terraform files.
- **Least-Privilege IAM:** `modules/iam` grants ECS Task Role scoped permissions only for the target S3 bucket, SQS queues, Textract, Bedrock foundation models, SES, and specific Secrets Manager ARNs.
