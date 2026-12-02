variable "environment" { type = string }
variable "aws_region" { type = string }
variable "private_subnet_ids" { type = list(string) }
variable "ecs_security_group_id" { type = string }
variable "execution_role_arn" { type = string }
variable "task_role_arn" { type = string }
variable "target_group_arn" { type = string }
variable "web_image" { type = string }
variable "worker_image" { type = string }
variable "s3_bucket_name" { type = string }
variable "upload_queue_url" { type = string }
variable "upload_queue_name" { type = string }
variable "web_log_group_name" { type = string }
variable "worker_log_group_name" { type = string }
variable "db_secret_arn" { type = string }
variable "jwt_secret_arn" { type = string }
variable "bedrock_model_id" { type = string }
variable "web_desired_count" { type = number }
variable "worker_min_count" { type = number }
variable "worker_max_count" { type = number }

resource "aws_ecs_cluster" "this" {
  name = "docflowai-${var.environment}"
  setting { name = "containerInsights"; value = "enabled" }
}

resource "aws_ecs_task_definition" "web" {
  family                   = "docflowai-web-${var.environment}"
  network_mode             = "awsvpc"
  requires_compatibilities = ["FARGATE"]
  cpu                      = "512"
  memory                   = "1024"
  execution_role_arn       = var.execution_role_arn
  task_role_arn            = var.task_role_arn

  container_definitions = jsonencode([{
    name      = "web"
    image     = var.web_image
    essential = true
    portMappings = [{ containerPort = 8080, protocol = "tcp" }]
    environment = [
      { name = "ASPNETCORE_ENVIRONMENT", value = "Production" },
      { name = "Storage__Provider", value = "AWS" },
      { name = "Storage__S3BucketName", value = var.s3_bucket_name },
      { name = "Storage__AwsRegion", value = var.aws_region },
      { name = "Ocr__Provider", value = "AWS" },
      { name = "Ai__Provider", value = "AWS" },
      { name = "Ai__BedrockModelId", value = var.bedrock_model_id },
      { name = "Queue__Provider", value = "AWS" },
      { name = "Queue__DocumentUploadQueueUrl", value = var.upload_queue_url },
      { name = "Email__Provider", value = "AWS" },
      { name = "Database__AutoCreateDatabase", value = "false" },
      { name = "Database__AutoApplyMigrations", value = "false" }
    ]
    secrets = [
      { name = "Jwt__SigningKey", valueFrom = var.jwt_secret_arn }
    ]
    logConfiguration = {
      logDriver = "awslogs"
      options = {
        awslogs-group         = var.web_log_group_name
        awslogs-region        = var.aws_region
        awslogs-stream-prefix = "web"
      }
    }
  }])
}

resource "aws_ecs_task_definition" "worker" {
  family                   = "docflowai-worker-${var.environment}"
  network_mode             = "awsvpc"
  requires_compatibilities = ["FARGATE"]
  cpu                      = "512"
  memory                   = "1024"
  execution_role_arn       = var.execution_role_arn
  task_role_arn            = var.task_role_arn

  container_definitions = jsonencode([{
    name      = "worker"
    image     = var.worker_image
    essential = true
    environment = [
      { name = "DOTNET_ENVIRONMENT", value = "Production" },
      { name = "Storage__Provider", value = "AWS" },
      { name = "Storage__S3BucketName", value = var.s3_bucket_name },
      { name = "Ocr__Provider", value = "AWS" },
      { name = "Ai__Provider", value = "AWS" },
      { name = "Ai__BedrockModelId", value = var.bedrock_model_id },
      { name = "Queue__Provider", value = "AWS" },
      { name = "Queue__DocumentUploadQueueUrl", value = var.upload_queue_url },
      { name = "Email__Provider", value = "AWS" },
      { name = "Database__AutoCreateDatabase", value = "false" },
      { name = "Database__AutoApplyMigrations", value = "false" }
    ]
    logConfiguration = {
      logDriver = "awslogs"
      options = {
        awslogs-group         = var.worker_log_group_name
        awslogs-region        = var.aws_region
        awslogs-stream-prefix = "worker"
      }
    }
  }])
}

# Dedicated one-shot task definition for serialized EF Core migrations in CI/CD
resource "aws_ecs_task_definition" "migrator" {
  family                   = "docflowai-migrator-${var.environment}"
  network_mode             = "awsvpc"
  requires_compatibilities = ["FARGATE"]
  cpu                      = "256"
  memory                   = "512"
  execution_role_arn       = var.execution_role_arn
  task_role_arn            = var.task_role_arn

  container_definitions = jsonencode([{
    name      = "migrator"
    image     = var.worker_image
    essential = true
    environment = [
      { name = "DOTNET_ENVIRONMENT", value = "Production" },
      { name = "Database__AutoCreateDatabase", value = "false" },
      { name = "Database__AutoApplyMigrations", value = "true" },
      { name = "Database__SeedInitialData", value = "true" }
    ]
    logConfiguration = {
      logDriver = "awslogs"
      options = {
        awslogs-group         = var.worker_log_group_name
        awslogs-region        = var.aws_region
        awslogs-stream-prefix = "migrator"
      }
    }
  }])
}

resource "aws_ecs_service" "web" {
  name            = "docflowai-web"
  cluster         = aws_ecs_cluster.this.id
  task_definition = aws_ecs_task_definition.web.arn
  desired_count   = var.web_desired_count
  launch_type     = "FARGATE"
  deployment_minimum_healthy_percent = 50
  deployment_maximum_percent         = 200

  network_configuration {
    subnets         = var.private_subnet_ids
    security_groups = [var.ecs_security_group_id]
  }
  load_balancer {
    target_group_arn = var.target_group_arn
    container_name   = "web"
    container_port   = 8080
  }
}

resource "aws_ecs_service" "worker" {
  name            = "docflowai-worker"
  cluster         = aws_ecs_cluster.this.id
  task_definition = aws_ecs_task_definition.worker.arn
  desired_count   = var.worker_min_count
  launch_type     = "FARGATE"

  network_configuration {
    subnets         = var.private_subnet_ids
    security_groups = [var.ecs_security_group_id]
  }
}

resource "aws_appautoscaling_target" "worker" {
  max_capacity       = var.worker_max_count
  min_capacity       = var.worker_min_count
  resource_id        = "service/${aws_ecs_cluster.this.name}/${aws_ecs_service.worker.name}"
  scalable_dimension = "ecs:service:DesiredCount"
  service_namespace  = "ecs"
}

resource "aws_appautoscaling_policy" "worker_sqs_scale" {
  name               = "docflowai-${var.environment}-worker-sqs"
  policy_type        = "TargetTrackingScaling"
  resource_id        = aws_appautoscaling_target.worker.resource_id
  scalable_dimension = aws_appautoscaling_target.worker.scalable_dimension
  service_namespace  = aws_appautoscaling_target.worker.service_namespace

  target_tracking_scaling_policy_configuration {
    target_value = 10.0
    customized_metric_specification {
      metric_name = "ApproximateNumberOfMessagesVisible"
      namespace   = "AWS/SQS"
      statistic   = "Average"
      dimensions { name = "QueueName"; value = var.upload_queue_name }
    }
  }
}
