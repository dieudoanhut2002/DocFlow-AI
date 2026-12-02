terraform {
  required_version = ">= 1.6.0"
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = "~> 5.70"
    }
  }
}

provider "aws" {
  region = var.aws_region
  default_tags {
    tags = {
      Project     = "DocFlowAI"
      Environment = var.environment
      ManagedBy   = "Terraform"
    }
  }
}

module "vpc" {
  source             = "./modules/vpc"
  environment        = var.environment
  vpc_cidr           = var.vpc_cidr
  availability_zones = var.availability_zones
}

module "security_groups" {
  source      = "./modules/security_groups"
  environment = var.environment
  vpc_id      = module.vpc.vpc_id
}

module "s3" {
  source      = "./modules/s3"
  environment = var.environment
  bucket_name = var.s3_bucket_name
}

module "sqs" {
  source      = "./modules/sqs"
  environment = var.environment
}

module "secrets" {
  source      = "./modules/secrets_manager"
  environment = var.environment
}

module "rds" {
  source                 = "./modules/rds"
  environment            = var.environment
  private_subnet_ids     = module.vpc.private_subnet_ids
  rds_security_group_id  = module.security_groups.rds_sg_id
  db_username            = var.db_username
  db_password_secret_arn = module.secrets.db_password_secret_arn
  instance_class         = var.rds_instance_class
  allocated_storage      = var.rds_allocated_storage
}

module "iam" {
  source          = "./modules/iam"
  environment     = var.environment
  s3_bucket_arn   = module.s3.bucket_arn
  sqs_queue_arns  = module.sqs.all_queue_arns
  secret_arns     = [module.secrets.db_password_secret_arn, module.secrets.jwt_secret_arn]
  bedrock_region  = var.aws_region
}

module "cloudwatch" {
  source           = "./modules/cloudwatch"
  environment      = var.environment
  retention_days   = var.log_retention_days
  monthly_budget   = var.monthly_budget_usd
  alert_email      = var.alert_email
  upload_queue_name = module.sqs.upload_queue_name
}

module "alb" {
  source                = "./modules/alb"
  environment           = var.environment
  vpc_id                = module.vpc.vpc_id
  public_subnet_ids     = module.vpc.public_subnet_ids
  alb_security_group_id = module.security_groups.alb_sg_id
}

module "ecs" {
  source                 = "./modules/ecs"
  environment            = var.environment
  aws_region             = var.aws_region
  private_subnet_ids     = module.vpc.private_subnet_ids
  ecs_security_group_id  = module.security_groups.ecs_sg_id
  execution_role_arn     = module.iam.ecs_execution_role_arn
  task_role_arn          = module.iam.ecs_task_role_arn
  target_group_arn       = module.alb.web_target_group_arn
  web_image              = var.web_image
  worker_image           = var.worker_image
  s3_bucket_name         = module.s3.bucket_name
  upload_queue_url       = module.sqs.upload_queue_url
  web_log_group_name     = module.cloudwatch.web_log_group_name
  worker_log_group_name  = module.cloudwatch.worker_log_group_name
  db_secret_arn          = module.secrets.db_password_secret_arn
  jwt_secret_arn         = module.secrets.jwt_secret_arn
  bedrock_model_id       = var.bedrock_model_id
  web_desired_count      = var.web_desired_count
  worker_min_count       = var.worker_min_count
  worker_max_count       = var.worker_max_count
  upload_queue_name      = module.sqs.upload_queue_name
}
