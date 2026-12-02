# DocFlow AI — Rollback Procedure

1. **Detect Failure:** CloudWatch alarms, failed `/health` probe, or DLQ growth.
2. **Application Rollback (ECS Fargate):**
   ```bash
   aws ecs update-service --cluster docflowai-prod --service docflowai-web --task-definition docflowai-web-prod:<PREV_REVISION>
   aws ecs update-service --cluster docflowai-prod --service docflowai-worker --task-definition docflowai-worker-prod:<PREV_REVISION>
   ```
3. **Database Schema Rollback:**
   - Prefer forward-fix migrations for additive/non-breaking changes.
   - If a breaking schema migration occurred, pause Web/Worker services (set desired count to 0), restore the pre-deployment Amazon RDS snapshot taken prior to the migration task, and redeploy the previous task definitions.
