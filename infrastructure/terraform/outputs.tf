output "alb_dns_name" {
  value = module.alb.alb_dns_name
}

output "s3_bucket_name" {
  value = module.s3.bucket_name
}

output "rds_endpoint" {
  value = module.rds.rds_endpoint
}

output "upload_queue_url" {
  value = module.sqs.upload_queue_url
}
