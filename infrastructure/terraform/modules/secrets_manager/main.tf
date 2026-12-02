variable "environment" { type = string }

resource "random_password" "db" {
  length  = 24
  special = false
}

resource "random_password" "jwt" {
  length  = 48
  special = false
}

resource "aws_secretsmanager_secret" "db_password" {
  name = "docflowai/${var.environment}/db-password"
}

resource "aws_secretsmanager_secret_version" "db_password" {
  secret_id     = aws_secretsmanager_secret.db_password.id
  secret_string = random_password.db.result
}

resource "aws_secretsmanager_secret" "jwt_key" {
  name = "docflowai/${var.environment}/jwt-signing-key"
}

resource "aws_secretsmanager_secret_version" "jwt_key" {
  secret_id     = aws_secretsmanager_secret.jwt_key.id
  secret_string = random_password.jwt.result
}

output "db_password_secret_arn" { value = aws_secretsmanager_secret.db_password.arn }
output "jwt_secret_arn"         { value = aws_secretsmanager_secret.jwt_key.arn }
