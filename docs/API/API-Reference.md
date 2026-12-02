# DocFlow AI — REST API Reference (`/api/v1`)

Interactive OpenAPI / Swagger UI is available at `/swagger` in Development.

## Authentication
- `POST /api/v1/auth/register` — Register company + owner account
- `POST /api/v1/auth/login` — Obtain JWT Bearer token (`Authorization: Bearer <token>`)

## Endpoints (All Tenant-Isolated & Permission-Protected)
- `/api/v1/tenants/current` (`GET`, `PUT`)
- `/api/v1/users` (`GET`, `POST /invite`)
- `/api/v1/documents` (`GET`, `GET /types`, `GET /{id}`, `POST /upload`, `PUT /{id}/extracted`, `POST /{id}/requeue`, `GET /{id}/file`, `DELETE /{id}`)
- `/api/v1/ocr/{documentId}` (`GET`)
- `/api/v1/extractions/{documentId}` (`GET`)
- `/api/v1/validation` (`GET /rules`, `POST /{documentId}/run`)
- `/api/v1/suppliers` (`GET`, `POST`, `PUT /{id}`)
- `/api/v1/purchase-orders` (`GET`, `GET /{id}`, `POST`)
- `/api/v1/goods-receipts` (`GET`, `POST`)
- `/api/v1/matching` (`GET`, `POST /execute`)
- `/api/v1/approvals` (`GET /pending`, `POST /{documentId}/submit`, `POST /{requestId}/act`)
- `/api/v1/reports/summary` (`GET`)
- `/api/v1/subscriptions` (`GET /plans`, `GET /current`)
- `/api/v1/notifications` (`GET`, `POST /{id}/read`)
