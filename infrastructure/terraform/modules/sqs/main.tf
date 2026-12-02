variable "environment" { type = string }

locals {
  queues = {
    upload       = "docflowai-${var.environment}-document-upload"
    ocr          = "docflowai-${var.environment}-ocr-processing"
    ai           = "docflowai-${var.environment}-ai-extraction"
    notification = "docflowai-${var.environment}-notification"
  }
}

resource "aws_sqs_queue" "dlq" {
  for_each                  = local.queues
  name                      = "${each.value}-dlq"
  message_retention_seconds = 1209600
  sqs_managed_sse_enabled   = true
}

resource "aws_sqs_queue" "main" {
  for_each                   = local.queues
  name                       = each.value
  visibility_timeout_seconds = 180
  receive_wait_time_seconds  = 10
  sqs_managed_sse_enabled    = true
  redrive_policy = jsonencode({
    deadLetterTargetArn = aws_sqs_queue.dlq[each.key].arn
    maxReceiveCount     = 3
  })
}

output "upload_queue_url"  { value = aws_sqs_queue.main["upload"].url }
output "upload_queue_name" { value = aws_sqs_queue.main["upload"].name }
output "all_queue_arns"    { value = values(aws_sqs_queue.main)[*].arn }
