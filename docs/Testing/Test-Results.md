# DocFlow AI — Test Execution Results

**Execution Date:** 2026-12-02  
**Command:** `dotnet test DocFlowAI.sln --no-restore`  
**Solution Build:** 0 Warnings, 0 Errors (.NET 10.0.403)

## 1. Automated Test Summary

| Test Project | Passed | Failed | Skipped | Total | Duration |
|---|---:|---:|---:|---:|---:|
| `DocFlowAI.UnitTests` | 11 | 0 | 0 | 11 | 189 ms |
| `DocFlowAI.IntegrationTests` | 5 | 0 | 0 | 5 | 16 s |
| `DocFlowAI.ArchitectureTests` | 4 | 0 | 0 | 4 | 78 ms |
| `DocFlowAI.EndToEndTests` | 1 | 0 | 0 | 1 | 8 s |
| **Total** | **21** | **0** | **0** | **21** | — |

## 2. Live Runtime & LocalDB Safety Verification
- Started `DocFlowAI.Web` (`--launch-profile http` on `http://localhost:5188`):
  - `GET /health` → `200 (Healthy)`
  - `GET /Account/Login` → `200`
  - `GET /swagger/v1/swagger.json` → `200 (38,554 bytes)`
- Verified `(localdb)\MSSQLLocalDB` databases via `sqlcmd`:
  - `DocFlowAI_Dev` created with `__DocFlowAppIdentity` (`ApplicationKey = DocFlowAI`, `SchemaVersion = 1.0.0`).
  - Existing databases (`EcommerceDb`, `NgocHienFashionDB`, `ABCBookShopDb`, `OcrDocumentDb`, `SmartHospitalDb`, `SmartRestaurantDb_v6`) untouched.

## 3. Not Tested Live (No AWS Credentials / Docker / Terraform CLI in Local Environment)
- `S3FileStorageService`, `AmazonTextractOcrService`, `AmazonBedrockExtractionService`, `SqsProcessingQueueService`, `SesEmailService`: compiled cleanly, not tested against live AWS endpoints due to missing AWS credentials.
- Terraform (`infrastructure/terraform/`) and Docker builds (`Dockerfile.web`, `Dockerfile.worker`): created and structured per specification; not applied to a live AWS account.
