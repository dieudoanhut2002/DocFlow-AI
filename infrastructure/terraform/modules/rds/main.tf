variable "environment" { type = string }
variable "private_subnet_ids" { type = list(string) }
variable "rds_security_group_id" { type = string }
variable "db_username" { type = string }
variable "db_password_secret_arn" { type = string }
variable "instance_class" { type = string }
variable "allocated_storage" { type = number }

data "aws_secretsmanager_secret_version" "db_pass" {
  secret_id = var.db_password_secret_arn
}

resource "aws_db_subnet_group" "this" {
  name       = "docflowai-${var.environment}-db-subnets"
  subnet_ids = var.private_subnet_ids
}

resource "aws_db_instance" "sqlserver" {
  identifier             = "docflowai-${var.environment}-sql"
  engine                 = "sqlserver-ex"
  engine_version         = "16.00"
  instance_class         = var.instance_class
  allocated_storage      = var.allocated_storage
  storage_encrypted      = true
  username               = var.db_username
  password               = data.aws_secretsmanager_secret_version.db_pass.secret_string
  db_subnet_group_name   = aws_db_subnet_group.this.name
  vpc_security_group_ids = [var.rds_security_group_id]
  publicly_accessible    = false
  backup_retention_period = 7
  skip_final_snapshot    = var.environment != "prod"
}

output "rds_endpoint" { value = aws_db_instance.sqlserver.endpoint }
