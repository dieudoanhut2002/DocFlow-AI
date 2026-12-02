# GIỚI THIỆU CHI TIẾT PHẦN MỀM DOCFLOW AI

**Tên sản phẩm:** DocFlow AI  
**Loại hình:** Nền tảng SaaS B2B đa khách hàng (Multi-Tenant B2B SaaS)  
**Thị trường mục tiêu:** Việt Nam & Quốc tế (mặc định tiếng Việt, hỗ trợ chuyển đổi tiếng Anh `vi-VN` / `en-US`)  
**Công nghệ lõi:** .NET 10 LTS, ASP.NET Core MVC + Razor + Bootstrap 5, SQL Server + EF Core 10, Kiến trúc Modular Monolith + Clean Architecture, sẵn sàng tích hợp AWS Cloud (S3, SQS, Textract, Bedrock, SES, RDS, ECS Fargate).

---

## 1. Tổng quan & Giá trị cốt lõi

**DocFlow AI** là nền tảng tự động hóa xử lý chứng từ tài chính – mua hàng và quy trình phê duyệt dành cho doanh nghiệp SME, công ty kế toán – kiểm toán, xuất nhập khẩu, bán lẻ, logistics và bộ phận thu mua.

Thay vì nhân viên phải mở từng tệp PDF, ảnh chụp hóa đơn hoặc XML để nhập liệu thủ công vào phần mềm kế toán/ERP, DocFlow AI khép kín toàn bộ vòng đời chứng từ theo luồng:

> **Tiếp nhận → Lưu trữ an toàn → Nhận dạng (OCR / Parse XML) → Trích xuất dữ liệu có cấu trúc → Chuẩn hóa → Kiểm tra quy tắc tài chính & thuế → Phát hiện trùng lặp → Đối chiếu 3 bên (Three-Way Matching) → Trình & Phê duyệt đa cấp → Xuất dữ liệu & Kiểm toán (Audit)**

### Nguyên tắc bảo toàn dữ liệu tài chính
- Mọi giá trị tiền tệ, đơn giá, số lượng, thuế đều dùng kiểu chính xác thập phân (`decimal(18,2)` / `decimal(18,4)`), tuyệt đối không dùng số thực dấu phẩy động (`float`/`double`).
- Hệ thống phân biệt rõ dữ liệu trích xuất gốc (`OriginalExtractedValue`), độ tin cậy (`ConfidenceScore`), vị trí tọa độ nguồn (`SourceGeometryJson`) và các chỉnh sửa thủ công (`IsManuallyCorrected`) — mọi thay đổi đều lưu dấu vết kiểm toán không thể chỉnh sửa.

---

## 2. Chi tiết các phân hệ chức năng

### 2.1. Quản lý Đa doanh nghiệp (Multi-Tenancy), Xác thực & Phân quyền (RBAC)
- **Kiến trúc Multi-Tenant cô lập dữ liệu:** Nhiều công ty (Tenant) dùng chung hạ tầng phần mềm nhưng dữ liệu được cô lập chặt chẽ theo `TenantId` ở 3 tầng: EF Core Global Query Filter, kiểm tra quyền sở hữu trong tầng Service, và tiền tố thư mục lưu trữ `tenants/{tenantId}/...`.
- **Xác thực & Quản lý phiên làm việc:**
  - Đăng ký doanh nghiệp mới (`/Account/Register`): tự động tạo tài khoản chủ sở hữu, doanh nghiệp, bộ quy tắc kiểm tra mặc định, quy trình duyệt mẫu và gói dùng thử.
  - Đăng nhập (`/Account/Login`), đăng xuất, đổi mật khẩu, quên mật khẩu & đặt lại mật khẩu qua token.
  - Chống tấn công brute-force (tự động khóa tạm thời 15 phút sau 5 lần đăng nhập sai), ghi nhật ký đăng nhập (`LoginAudits`), cookie `HttpOnly` + bảo vệ CSRF (`AntiForgeryToken`), và hỗ trợ JWT Bearer cho tích hợp API.
  - Hỗ trợ một người dùng tham gia nhiều doanh nghiệp và chuyển đổi nhanh giữa các doanh nghiệp tại `/Account/Profile`.
- **Onboarding qua lời mời & Ma trận vai trò (9 vai trò, 26 quyền chi tiết):**
  - Gửi lời mời tham gia qua token (`/Settings/Users` → `/Account/AcceptInvitation`).
  - Các vai trò mặc định: `TenantOwner` (Chủ doanh nghiệp), `TenantAdmin` (Quản trị doanh nghiệp), `Accountant` (Kế toán), `ProcurementManager` (Quản lý mua hàng), `DocumentOperator` (Nhân viên chứng từ), `Approver` (Người phê duyệt), `Auditor` (Kiểm toán viên), `ReadOnly` (Chỉ xem), và `SystemAdmin` (Quản trị toàn nền tảng ở khu vực riêng `/Admin`).
  - Quản trị viên doanh nghiệp có thể tùy chỉnh quyền chi tiết theo từng vai trò tại `/Settings/Roles`.

---

### 2.2. Bảng điều khiển tổng quan (Executive Dashboard)
Trang chủ (`/`) hiển thị trực quan các chỉ số vận hành thực tế từ cơ sở dữ liệu:
- **12 thẻ KPI thời gian thực:** Tổng chứng từ, Nhận hôm nay, Chờ OCR, Đang xử lý, Cần rà soát, Lỗi xử lý (kèm tỷ lệ % lỗi), Chờ phê duyệt, Đã phê duyệt, Bị từ chối, Phát hiện trùng, Chi phí xử lý ước tính (USD), Thời gian xử lý trung bình (giây).
- **Bộ lọc đa chiều:** Lọc theo khoảng ngày, loại chứng từ, trạng thái xử lý, nhà cung cấp.
- **Biểu đồ phân tích (Chart.js):** Xu hướng số lượng chứng từ theo ngày, phân bổ theo trạng thái, phân bổ độ tin cậy OCR, và bảng Top Nhà cung cấp có giá trị hóa đơn cao nhất.
- **Nạp dữ liệu mẫu nhanh:** Nút **"Nhập dữ liệu mẫu (XML/PO/GR)"** giúp tạo nhanh Nhà cung cấp FPT demo, Đơn đặt hàng `PO-2026-001`, Phiếu nhập kho `GR-2026-001` (có chênh lệch 1 màn hình để minh họa đối chiếu 3 bên) và Hóa đơn điện tử XML mẫu chuẩn TT78 (`0000128`).

---

### 2.3. Quản lý & Lưu trữ chứng từ (`/Documents`)
- **Hỗ trợ 8 loại chứng từ:** Hóa đơn mua hàng, Hóa đơn bán hàng, Đơn đặt hàng (PO), Phiếu nhập kho, Phiếu giao hàng, Hợp đồng, Phiếu chi / Ủy nhiệm chi, Chứng từ khác.
- **Hỗ trợ 9 định dạng tệp:** `.pdf`, `.png`, `.jpg`, `.jpeg`, `.tif`, `.tiff`, `.xml`, `.xlsx`, `.docx`.
- **Tải lên an toàn & hàng loạt (`/Documents/Upload`):**
  - Hỗ trợ chọn nhiều tệp hoặc kéo & thả (Drag & Drop), hiển thị tiến trình tải lên theo phần trăm và nút hủy giữa chừng.
  - Theo dõi kênh tiếp nhận (`ManualUpload`, `BulkImport`, `Email`, `Api`, `Integration`).
  - **Bảo mật file upload:** Không tin tưởng đuôi tệp; kiểm tra đồng thời phần mở rộng, MIME type, chữ ký nhị phân (magic bytes: `%PDF`, PNG, JPEG, TIFF, PK ZIP/Office, XML) và chặn tệp giả mạo hoặc XML chứa `<script>` / HTML injection; tính mã băm SHA-256.
  - Giới hạn kích thước (mặc định 25 MB/tệp) và số lượng (mặc định 20 tệp/lô) có thể cấu hình tại Hồ sơ công ty.
- **Danh sách & Quản lý chứng từ:**
  - Bộ lọc theo từ khóa (số hóa đơn, tên/MST nhà cung cấp), loại chứng từ, trạng thái, khoảng ngày.
  - Phân trang, chọn nhiều dòng để đưa vào hàng đợi xử lý lại (`BulkRequeue`), xem nhanh cảnh báo trùng lặp, và xuất danh sách ra **Excel (.xlsx)**.
  - Chế độ xem chuyên biệt: *Tất cả chứng từ*, *Cần rà soát* (`/Documents/PendingReview`), *Lỗi xử lý* (`/Documents/ProcessingErrors`), *Trùng lặp* (`/Documents/Duplicates`).
- **Giao diện chi tiết 2 màn hình (`/Documents/Details/{id}`):**
  - **Panel trái (Trình xem tài liệu gốc):** Xem trực tiếp PDF/ảnh/văn bản XML với các nút phóng to, thu nhỏ, xoay 90°, đặt lại 100%, tải file gốc (qua endpoint kiểm tra quyền tenant, không bao giờ lộ đường dẫn vật lý). Khi bấm vào một trường dữ liệu bên phải có tọa độ OCR (`SourceGeometryJson`), khung đỏ sẽ tự động highlight vùng tương ứng trên tài liệu.
  - **Panel phải (5 tab nghiệp vụ):**
    1. *Dữ liệu trích xuất:* Biểu mẫu chỉnh sửa trực tiếp các trường hóa đơn (số hóa đơn, ký hiệu, ngày lập, NCC, MST, tiền hàng, chiết khấu, VAT, tổng thanh toán), nút đối chiếu 3 bên nhanh, và bảng độ tin cậy/phương pháp trích xuất từng trường.
    2. *Kiểm tra:* Danh sách các lỗi (`Error`), cảnh báo (`Warning`) và thông tin (`Information`) kèm giá trị kỳ vọng vs thực tế.
    3. *OCR & Dòng hàng:* Bảng chi tiết từng dòng hàng hóa/dịch vụ (`LineItems`) và văn bản OCR thô.
    4. *Trùng lặp:* Danh sách ứng viên trùng lặp kèm điểm tương đồng và nút xác nhận *Hợp lệ* / *Xác nhận trùng*.
    5. *Lịch sử:* Lịch sử phê duyệt, nhật ký kiểm toán (`AuditLogs`) và log từng bước xử lý của Worker.

---

### 2.4. Pipeline xử lý bất đồng bộ, OCR & Trích xuất AI
- **Kiến trúc Outbox + Queue + Worker:**
  - Tải lên HTTP không bị chặn; chứng từ sau khi lưu tệp sẽ ghi bản ghi `Document`, `DocumentProcessingJob` (với `IdempotencyKey` chống xử lý trùng lặp) và `OutboxMessage` trong một transaction.
  - Worker (`DocFlowAI.Worker` hoặc `EmbeddedLocalWorkerService` ở chế độ Development) xử lý qua 16 trạng thái hợp lệ được kiểm soát chặt chẽ bởi `DocumentStateMachine` (không cho phép nhảy trạng thái tùy tiện).
  - Hỗ trợ retry tự động theo exponential backoff (tối đa 3 lần) trước khi chuyển sang trạng thái lỗi/Dead-Letter, kèm theo theo dõi chi phí và thời gian xử lý (`AiUsageRecords`).
- **2 chế độ OCR (`IOcrService`):**
  - **Chế độ Local Development (`LocalDevelopmentOcrService`):**
    - Với **Hóa đơn điện tử XML Việt Nam** (Thông tư 78/2021/TT-BTC, Nghị định 123/2020/NĐ-CP): phân tích xác định (deterministic parsing) các thẻ `<HDon>`, `<DLHDon>`, `<TTChung>`, `<NBan>`, `<NMua>`, `<DSHHDVu>`, `<TToan>` với độ tin cậy 100% mà không tốn chi phí AI/OCR.
    - Với **PDF có lớp văn bản:** trích xuất văn bản và tọa độ từng dòng theo từng trang bằng thư viện `PdfPig`.
    - Với **Ảnh / PDF scan:** ghi nhận thông báo trung thực về giới hạn OCR cục bộ khi chưa kết nối Amazon Textract.
  - **Chế độ AWS Production (`AmazonTextractOcrService`):** Tự động chọn `AnalyzeExpenseAsync` cho hóa đơn/phiếu thu, `AnalyzeDocumentAsync` (Tables + Forms) cho đơn hàng/hợp đồng, và `DetectDocumentTextAsync` cho tài liệu khác.
- **2 chế độ Trích xuất dữ liệu (`IAiExtractionService`):**
  - **Rule-Based (`RuleBasedExtractionService`):** Chuẩn hóa ngày tháng, số tiền định dạng Việt Nam/Quốc tế và trích xuất theo mẫu biểu thức chính quy tiếng Việt/Anh kèm tọa độ dòng OCR.
  - **Amazon Bedrock (`AmazonBedrockExtractionService`):** Gọi `ConverseAsync` theo cấu hình `BedrockModelId` (mặc định Claude 3.5 Sonnet) với prompt ép trả về JSON chuẩn hóa, cấm bịa đặt giá trị thiếu, và đo lường `InputTokens`/`OutputTokens`.

---

### 2.5. Kiểm tra hợp lệ (Validation Engine) & Phát hiện trùng lặp
- **Bộ quy tắc cấu hình được (`/Settings/ValidationRules`):** Doanh nghiệp có thể bật/tắt hoặc điều chỉnh mức độ (`Error`, `Warning`, `Information`) cho từng quy tắc:
  - *Bắt buộc:* Số hóa đơn (`REQ_DOC_NUMBER`), ngày lập (`REQ_ISSUE_DATE`), thông tin NCC (`REQ_SUPPLIER`), tổng tiền hợp lệ (`REQ_TOTAL_AMOUNT`).
  - *Tài chính:* Kiểm tra phép tính từng dòng `Số lượng × Đơn giá - Chiết khấu = Thành tiền` (`FIN_LINE_MATH`), tổng các dòng khớp cộng tiền hàng, kiểm tra tiền tính thuế + VAT + phí = tổng thanh toán (`FIN_TOTAL_MATH`) theo dung sai làm tròn cấu hình được (`RoundingTolerance`).
  - *Nghiệp vụ Việt Nam:* Kiểm tra cấu trúc và số kiểm tra Mod-11 của Mã số thuế 10 số hoặc 13 số chi nhánh (`BUS_VN_MST`), cảnh báo ngày hóa đơn bất hợp lý (`BUS_DATE_SANITY`).
- **Phát hiện trùng lặp đa tín hiệu:** So sánh đồng thời mã băm tệp `SHA-256`, số hóa đơn + ký hiệu + MST nhà cung cấp, ngày lập và tổng tiền; phân loại thành `ExactFileDuplicate`, `SameInvoiceDifferentFile`, `PotentialDuplicate` hoặc `SimilarLegitimate`. Hệ thống không tự động xóa chứng từ trùng mà đưa vào hàng đợi rà soát.

---

### 2.6. Quản lý Mua hàng & Đối chiếu 3 bên (Three-Way Matching)
- **Quản lý Nhà cung cấp (`/Suppliers`):** Thêm/sửa/ngừng kích hoạt NCC, tìm kiếm theo mã/tên/MST, xem lịch sử chứng từ & tổng giá trị hóa đơn của từng NCC, hỗ trợ **Nhập/Xuất Excel**.
- **Quản lý Đơn đặt hàng – PO (`/Procurement/PurchaseOrders`):** Tạo PO nhiều dòng hàng với tính toán tự động thành tiền, chiết khấu, VAT; theo dõi vòng đời (`Draft`, `Submitted`, `Approved`, `PartiallyReceived`, `FullyReceived`, `Closed`, `Cancelled`); hỗ trợ **Nhập PO từ Excel**.
- **Quản lý Phiếu nhập kho – GR (`/Procurement/GoodsReceipts`):** Lập phiếu nhập kho gắn với PO, ghi nhận số lượng đặt, số lượng thực nhận, số lượng bị từ chối (cho phép nhận hàng nhiều đợt / partial receipt) và tự động cập nhật trạng thái nhận hàng của PO.
- **Đối chiếu 3 bên tự động (`/Procurement/Matching`):**
  - So sánh **Đơn đặt hàng (PO) ↔ Phiếu nhập kho (GR) ↔ Hóa đơn NCC** trên các chiều: Nhà cung cấp, Tiền tệ, Danh mục hàng hóa, Số lượng (đặt vs nhận vs xuất hóa đơn), Đơn giá, Tổng tiền và Trạng thái giao hàng theo dung sai `%` cấu hình của Tenant.
  - Phân loại kết quả: `Matched`, `MatchedWithWarnings`, `PartiallyMatched`, `Mismatched`, `AwaitingDocuments`.
  - Liệt kê chi tiết từng sai lệch (`MatchingDiscrepancies`), hỗ trợ xác nhận xử lý từng sai lệch hoặc phê duyệt ngoại lệ có lý do bắt buộc (`OverrideMatching`).
  - **Chốt an toàn:** Hóa đơn đang `Mismatched` (hoặc còn cảnh báo trùng lặp nghiêm trọng chưa xử lý) sẽ bị chặn trình phê duyệt trừ khi có ngoại lệ hợp lệ.

---

### 2.7. Quy trình Phê duyệt, Thông báo & Báo cáo
- **Quy trình phê duyệt đa cấp (`/Settings/Workflows` & `/Approvals`):**
  - Cấu hình quy trình theo loại chứng từ, ngưỡng giá trị tối thiểu/tối đa, phòng ban, các bước tuần tự, vai trò/người duyệt và thời hạn SLA (giờ).
  - Hộp thư phê duyệt (*Của tôi* / *Tất cả*) hỗ trợ 4 thao tác: **Duyệt**, **Trả lại sửa**, **Từ chối (bắt buộc nhập lý do)**, và **Ủy quyền** cho thành viên khác.
  - Chứng từ sau khi duyệt xong bước cuối có thể **Chốt sổ (`Finalize`)** để khóa không cho xóa.
- **Hệ thống Thông báo (`/Notifications`):**
  - Thông báo in-app kèm badge số lượng chưa đọc trên thanh điều hướng cho các sự kiện: xử lý xong, lỗi xử lý, phát hiện trùng lặp, yêu cầu phê duyệt, đã duyệt/từ chối.
  - Gửi email qua `LocalDevelopmentEmailService` (ghi log cục bộ) hoặc **Amazon SES** ở Production, kèm bảng theo dõi trạng thái gửi (`NotificationDeliveries`) và điểm mở rộng `INotificationChannel` (Telegram stub).
- **Báo cáo & Phân tích (`/Reports`):**
  - Tổng hợp theo bộ lọc ngày, nhà cung cấp: sản lượng theo tháng, hóa đơn & tổng tiền & VAT theo NCC, số chứng từ chờ duyệt/lỗi/trùng, sai lệch đối chiếu 3 bên đang mở, độ tin cậy OCR trung bình, chi phí xử lý ước tính, thời gian xử lý trung bình và năng suất theo từng người dùng.
  - Hỗ trợ xuất báo cáo ra **Excel (.xlsx)** nhiều sheet và **PDF (.pdf)** (dùng thư viện QuestPDF).

---

### 2.8. Quản lý Gói dịch vụ SaaS (Subscription & Billing)
Tại `/Settings/Subscription`, hệ thống quản lý 4 gói cước và thực thi hạn mức thực tế (upload quota, dung lượng MB, số user, lượt AI/tháng):

| Gói dịch vụ | Giá tháng (VND) | Chứng từ / tháng | Lưu trữ | Người dùng | Lượt AI / tháng | Tính năng nổi bật |
|---|---:|---:|---:|---:|---:|---|
| **Miễn phí (Free)** | 0 ₫ | 50 | 250 MB | 1 | 25 | OCR cơ bản, Dashboard |
| **Khởi đầu (Starter)** | 990.000 ₫ | 500 | 2.048 MB | 5 | 500 | Trích xuất AI, Quy trình duyệt, Xuất báo cáo |
| **Doanh nghiệp (Business)** | 2.990.000 ₫ | 3.000 | 10.240 MB | 25 | 3.000 | Đối chiếu 3 bên, Quy trình duyệt, Báo cáo, REST API |
| **Tập đoàn (Enterprise)** | 9.900.000 ₫ | 50.000 | 102.400 MB | 200 | 50.000 | Toàn bộ tính năng, hạn mức mở rộng |

- Khi gần đạt giới hạn (>= 80%), giao diện hiển thị cảnh báo; khi vượt hạn mức, hệ thống chặn tải lên thêm.
- Lưu lịch sử thanh toán (`BillingRecords`) và hỗ trợ cổng thanh toán chuyển khoản xác nhận thủ công (`ManualPaymentGateway` qua `IPaymentGateway`) sẵn sàng mở rộng cho cổng thanh toán Việt Nam.

---

### 2.9. REST API v1 & Tích hợp hệ thống ngoài
Toàn bộ API được định phiên bản tại `/api/v1/*` với tài liệu OpenAPI/Swagger tại `/swagger`, hỗ trợ xác thực **JWT Bearer** (kèm Rate Limiting `auth` và `api`):
- `/api/v1/auth` (đăng ký, đăng nhập cấp JWT)
- `/api/v1/tenants`, `/api/v1/users`
- `/api/v1/documents`, `/api/v1/ocr`, `/api/v1/extractions`, `/api/v1/validation`
- `/api/v1/suppliers`, `/api/v1/purchase-orders`, `/api/v1/goods-receipts`, `/api/v1/matching`
- `/api/v1/approvals`, `/api/v1/reports`, `/api/v1/subscriptions`, `/api/v1/notifications`

---

### 2.10. Hạ tầng Production AWS & Triển khai tự động
- **Container hóa:** `Dockerfile.web`, `Dockerfile.worker` và `docker-compose.yml` cho chạy container cục bộ.
- **Infrastructure as Code (Terraform):** Các module tái sử dụng trong `infrastructure/terraform/modules/` cho VPC, Security Groups, Private S3 Bucket (AES256 + Versioning + Lifecycle Glacier), SQS + DLQs, RDS SQL Server (Private subnet + mã hóa), Secrets Manager, IAM Least Privilege, ALB, ECS Fargate (Web, Worker autoscaling theo độ sâu SQS, Migrator task tách riêng), CloudWatch Logs/Alarms và AWS Budgets.
- **CI/CD (GitHub Actions):** Tự động Build → Chạy Unit & Architecture Tests → Build Docker → Push ECR → Chạy task Migration tuần tự → Rolling Deploy ECS Web & Worker → Kiểm tra `/health`.
