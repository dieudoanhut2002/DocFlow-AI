variable "environment" { type = string }
variable "retention_days" { type = number }
variable "monthly_budget" { type = number }
variable "alert_email" { type = string }
variable "upload_queue_name" { type = string }

resource "aws_cloudwatch_log_group" "web" {
  name              = "/ecs/docflowai-${var.environment}-web"
  retention_in_days = var.retention_days
}

resource "aws_cloudwatch_log_group" "worker" {
  name              = "/ecs/docflowai-${var.environment}-worker"
  retention_in_days = var.retention_days
}

resource "aws_cloudwatch_metric_alarm" "dlq_depth" {
  alarm_name          = "docflowai-${var.environment}-upload-dlq-not-empty"
  comparison_operator = "GreaterThanThreshold"
  evaluation_periods  = 1
  metric_name         = "ApproximateNumberOfMessagesVisible"
  namespace           = "AWS/SQS"
  period              = 300
  statistic           = "Sum"
  threshold           = 0
  dimensions          = { QueueName = "${var.upload_queue_name}-dlq" }
}

resource "aws_budgets_budget" "monthly" {
  name         = "docflowai-${var.environment}-monthly-budget"
  budget_type  = "COST"
  limit_amount = tostring(var.monthly_budget)
  limit_unit   = "USD"
  time_unit    = "MONTHLY"

  notification {
    comparison_operator        = "GREATER_THAN"
    threshold                  = 80
    threshold_type             = "PERCENTAGE"
    notification_type          = "ACTUAL"
    subscriber_email_addresses = [var.alert_email]
  }
}

output "web_log_group_name"    { value = aws_cloudwatch_log_group.web.name }
output "worker_log_group_name" { value = aws_cloudwatch_log_group.worker.name }
