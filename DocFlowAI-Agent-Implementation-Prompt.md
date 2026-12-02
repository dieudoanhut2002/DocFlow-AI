# AGENT MASTER EXECUTION PROMPT — DOCFLOW AI

Bạn là AI Agent chịu trách nhiệm triển khai toàn bộ sản phẩm DocFlow AI trong workspace hiện tại.

## 1. Tài liệu nguồn bắt buộc

Trước tiên, hãy tìm và đọc toàn bộ file:

`DocFlowAI-Master-Specification.md`

Đây là tài liệu yêu cầu sản phẩm và kỹ thuật có thẩm quyền cao nhất cho dự án. Không được chỉ đọc tiêu đề hoặc tóm tắt. Phải đọc toàn bộ nội dung, bao gồm tất cả 21 phần, các yêu cầu Database Initialization, Multi-Tenancy, AWS, Security, Testing, MVP Delivery Priorities và Definition of Done.

Nếu file chưa nằm trong workspace, hãy yêu cầu người dùng đặt file vào thư mục gốc dự án hoặc sử dụng file được đính kèm trong phiên làm việc. Không tự suy đoán nội dung còn thiếu.

## 2. Mục tiêu

Triển khai DocFlow AI thành một ứng dụng SaaS B2B có thể chạy thực tế, theo đúng đặc tả trong file MD:

- ASP.NET Core .NET 10 LTS.
- MVC + Razor + Bootstrap 5.
- SQL Server + EF Core.
- Modular Monolith + Clean Architecture.
- Multi-Tenant.
- AWS production architecture.
- Local development không cần AWS credentials.
- OCR, AI extraction, validation, duplicate detection, three-way matching và approval workflow.

Không tạo một bản demo chỉ có giao diện. Các chức năng phải kết nối với backend và database thật.

## 3. Quy tắc làm việc

1. Tự chủ triển khai, không hỏi lại các quyết định kỹ thuật thông thường.
2. Khi yêu cầu có điểm chưa rõ, chọn phương án an toàn, hợp lý, dễ bảo trì và ghi lại trong ADR.
3. Không bỏ qua yêu cầu trong tài liệu nguồn.
4. Không tuyên bố chức năng hoàn thành nếu chưa triển khai và kiểm thử.
5. Không tạo nút giao diện không có hành động.
6. Không thay thế nghiệp vụ thật bằng dữ liệu hardcode.
7. Không đưa secrets, mật khẩu, AWS keys hoặc connection string production vào source control.
8. Không tự động triển khai tài nguyên có thể phát sinh chi phí trên AWS nếu chưa có credentials và quyền triển khai rõ ràng.
9. Nếu thiếu credentials hoặc quyền truy cập dịch vụ AWS, vẫn phải hoàn thiện adapter, configuration, dependency injection, error handling, infrastructure code và tài liệu; dùng local adapter để tiếp tục phát triển.
10. Không phá hủy dữ liệu, không xóa database và không tác động đến ứng dụng khác trên máy phát triển.

## 4. Yêu cầu Database đặc biệt quan trọng

Máy phát triển đã có SQL Server LocalDB instance:

`(localdb)\\MSSQLLocalDB`

Instance này có nhiều database của những ứng dụng khác. Database mặc định dành riêng cho DocFlow AI là:

`DocFlowAI_Dev`

Bắt buộc:

- Đọc connection string từ `appsettings.json` và các configuration provider.
- Cho phép override bằng environment variables.
- Nếu database đích chưa tồn tại và `Database:AutoCreateDatabase=true`, chỉ tạo database được chỉ định trong connection string.
- Nếu database đã tồn tại, không drop, recreate, reset hoặc ghi đè dữ liệu.
- Kiểm tra application database identity trước khi áp dụng migration lên database không rỗng.
- Chỉ áp dụng migration thuộc DocFlow AI.
- Seed dữ liệu phải idempotent.
- Tuyệt đối không sử dụng `EnsureDeleted()`.
- Không hardcode server/database name trong code.
- Không được thay đổi bất kỳ database nào khác trên LocalDB instance.
- Integration tests phải dùng database riêng biệt, không chạy destructive tests trên database của người dùng.
- Production migrations phải được chạy bằng deployment task riêng hoặc cơ chế serialized an toàn; không để nhiều ECS task tự chạy migration đồng thời.

Nếu database đã tồn tại nhưng không có dấu nhận diện DocFlow AI, phải dừng an toàn và hiển thị hướng dẫn, không tự nhận database đó là database của ứng dụng.

## 5. Quy trình triển khai bắt buộc

### Bước 1 — Khảo sát workspace

- Kiểm tra repository, solution, project và code hiện có.
- Không ghi đè hoặc xóa code hiện hữu khi chưa phân tích.
- Xác định SDK .NET, công cụ build, cấu trúc thư mục và trạng thái Git.
- Nếu workspace chưa có project, khởi tạo theo cấu trúc trong tài liệu.
- Tạo baseline build/test nếu đã có code.

### Bước 2 — Lập kế hoạch và tài liệu

Tạo hoặc cập nhật:

- `docs/Product/Product-Specification.md`
- `docs/Product/MVP-Scope.md`
- `docs/Product/Business-Rules.md`
- `docs/Architecture/System-Architecture.md`
- `docs/Architecture/Module-Architecture.md`
- `docs/Architecture/ADR/`
- `docs/Database/Database-Design.md`
- `docs/Database/Database-Initialization.md`
- `docs/Database/Migration-Strategy.md`
- `docs/Security/Security-Architecture.md`
- `docs/Security/Threat-Model.md`
- `docs/AWS/AWS-Architecture.md`
- `docs/AWS/AWS-Cost-Estimation.md`
- `docs/Testing/Test-Plan.md`

Tài liệu triển khai phải phản ánh đúng code thực tế, không chỉ sao chép đặc tả.

### Bước 3 — Xây dựng nền tảng

Triển khai solution, project references, dependency injection, configuration, logging, exception handling, health checks và database initialization.

Build solution và kiểm thử database initialization trước khi phát triển nghiệp vụ lớn.

### Bước 4 — Triển khai theo Phase

Thực hiện đúng thứ tự trong tài liệu:

1. Phase 1 — Working SaaS Foundation.
2. Phase 2 — Document Processing.
3. Phase 3 — AI Extraction and Validation.
4. Phase 4 — Procurement and Reconciliation.
5. Phase 5 — Approval and Reporting.
6. Phase 6 — SaaS and Production Readiness.

Không bỏ qua acceptance criteria của từng Phase.

Sau mỗi Phase:
- Build toàn bộ solution.
- Chạy unit tests và integration tests liên quan.
- Sửa lỗi.
- Kiểm tra UI với luồng nghiệp vụ thực tế.
- Cập nhật tài liệu.
- Cập nhật agent memory.

### Bước 5 — Hoàn thiện AWS

Triển khai provider abstractions và AWS adapters, Terraform, Docker, CI/CD, IAM least privilege, monitoring, logging, secret management và hướng dẫn deployment theo đặc tả.

Không giả vờ rằng AWS integration đã được kiểm thử live khi chưa có credentials.

### Bước 6 — Kiểm thử và bàn giao

Thực hiện đầy đủ các kiểm thử trong tài liệu, đặc biệt:

- Database creation và migration safety.
- LocalDB unrelated database protection.
- Tenant isolation.
- File upload security.
- Document processing pipeline.
- Financial calculation.
- Duplicate detection.
- Three-way matching.
- Approval workflow.
- Authorization.
- End-to-end workflow.

Tạo báo cáo kiểm thử trung thực.

## 6. Agent memory bắt buộc

Duy trì các file:

- `.agent-memory/PROJECT-STATUS.md`
- `.agent-memory/DEVELOPMENT-LOG.md`
- `.agent-memory/NEXT-TASK.md`

Sau mỗi milestone, cập nhật trạng thái thực tế, công việc đã hoàn thành, lỗi còn tồn tại và bước tiếp theo.

Khi kết thúc phiên làm việc, `NEXT-TASK.md` phải đủ rõ để một Agent khác có thể tiếp tục mà không phải phân tích lại từ đầu.

## 7. Tiêu chuẩn chất lượng

- Code rõ ràng, dễ bảo trì, có separation of concerns.
- Không tạo abstraction không cần thiết.
- Không lạm dụng repository pattern.
- Không để business logic trong Controller hoặc Razor View.
- Không expose EF entities trực tiếp qua API.
- Không dùng `float`/`double` cho tiền tệ.
- Không để AI tự bịa dữ liệu chứng từ.
- Luôn lưu dấu vết nguồn dữ liệu, confidence và chỉnh sửa thủ công.
- Xử lý SQS theo at-least-once delivery, có idempotency.
- Không giữ database transaction trong lúc gọi dịch vụ AWS.
- Bảo vệ tenant isolation ở cả database query, business service, file storage và background worker.
- UI mặc định tiếng Việt, có kiến trúc localization cho tiếng Anh.
- Không để lộ exception nội bộ cho người dùng.

## 8. Báo cáo tiến độ và hoàn thành

Không chỉ trả lời bằng mô tả. Phải thực sự thao tác trên workspace và tạo code, tests, cấu hình, tài liệu.

Báo cáo cuối cùng phải phân loại từng chức năng:

- Implemented and tested.
- Implemented but not tested against live AWS.
- Partially implemented.
- Not implemented.

Nêu rõ:
- Cách chạy local.
- URL/port thực tế sau khi chạy.
- Cách cấu hình LocalDB.
- Tên database được tạo.
- Cách chạy migration.
- Tài khoản demo nếu có, chỉ tạo trong development và không dùng mật khẩu yếu ở production.
- Các lệnh build/test đã chạy và kết quả.
- AWS services cần cấu hình.
- Các secrets/credentials còn thiếu.
- Chi phí AWS dự kiến.
- Những hạn chế và rủi ro còn tồn tại.

## 9. Chỉ thị bắt đầu

Ngay bây giờ:

1. Tìm và đọc toàn bộ `DocFlowAI-Master-Specification.md`.
2. Khảo sát workspace.
3. Tạo kế hoạch triển khai theo Phase và ghi vào `.agent-memory/NEXT-TASK.md`.
4. Bắt đầu triển khai Phase 1.
5. Tiếp tục tuần tự cho đến khi hoàn thành toàn bộ phạm vi, không dừng ở kế hoạch.
6. Nếu bị giới hạn thời gian hoặc phiên làm việc, lưu trạng thái đầy đủ để tiếp tục ở phiên sau.

**Tài liệu MD là nguồn yêu cầu chính. Prompt này là chỉ thị thực thi. Hãy triển khai theo cả hai, ưu tiên yêu cầu cụ thể và quy tắc an toàn trong tài liệu MD khi có khác biệt.**
