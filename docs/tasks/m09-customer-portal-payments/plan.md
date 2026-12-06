# M09 - Kế hoạch triển khai

Tham chiếu: `requirements.md` (cùng thư mục), `docs/design.md`, `.agents/skills/ccm-workflow`.
Trạng thái: **chờ duyệt cùng requirements**. Chưa sửa file nguồn nào.

## 0. Chốt trước khi code (cần bạn trả lời)

1. Đồng ý 3 giả định ở mục 7 của `requirements.md`, đặc biệt:
   - thêm file JS `qrcode` (MIT) vendored để vẽ QR;
   - email trùng khách hàng có sẵn thì **chặn đăng ký** (50031), khách cũ do Quản lý cấp tài khoản;
   - chạy lại bộ SQL sẽ **xóa DB dev** hiện tại.
2. Nếu bạn muốn **giữ dữ liệu đang có**, mình phải làm thêm nhánh script `ALTER` (ngoài phạm vi hiện
   tại) — nói rõ để mình bổ sung vào kế hoạch trước khi bắt đầu.

Không có xác nhận ở bước này thì không sửa code.

## 1. Thứ tự thực hiện

Đúng nguyên tắc "SQL → Service → Controller → View" và chia 4 giai đoạn như requirements. Sau mỗi
giai đoạn app phải build được; test một lượt ở cuối (GĐ4 xong) trên `CustomerCareDB_Test`.

| Bước | Nội dung | Kết quả kiểm tra được |
|---|---|---|
| 1 | Sửa `database/01_CreateTables.sql`: bảng mới, cột thuế, trạng thái, index, CHECK, bỏ `Pending` | Chạy file 01 sạch trên SQL Server |
| 2 | Sửa `database/02_Function_View_Proc_Trigger.sql`: trigger thuế, view, procedure quy trình, procedure danh mục, mã lỗi 50016-50030 | Chạy file 02 sạch; thử tay từng procedure |
| 3 | Sửa `database/03_SampleData.sql`: thuế sản phẩm, loại chăm sóc, loại yêu cầu, ngân hàng, tài khoản công ty, hợp đồng mẫu ở các trạng thái, 2 tài khoản khách demo | File 03 chạy sạch, `TotalValue = SubTotal + TaxAmount` |
| 4 | Scaffold lại `ApplicationDbContext` + entity; cập nhật `ApplicationDbContext.Custom.cs` (`UseSqlOutputClause(false)` cho bảng có trigger mới: `CARE`, `SERVICE_REQUEST`, `INVOICE` nếu cần) | `dotnet build` sạch, app kết nối DB mới |
| 5 | `Helpers/WorkConstants.cs`: trạng thái hợp đồng/hóa đơn/thanh toán/yêu cầu, role `Customer`; `Helpers/Utils.cs`: dịch mã lỗi mới | Unit test ánh xạ mã lỗi |
| 6 | Services: `ContractService` (thuế, gửi, phản hồi, hóa đơn, thanh toán), `InvoiceService`, `PaymentService`, `VietQrService`, `CareTypeService`, `ServiceTypeService`, `ServiceRequestService`, `CustomerAccountService`, `PaymentProofService` | Service trả DTO, không trả entity tracked |
| 7 | Staff controllers/views: `/contracts` bổ sung thuế + nút quy trình; `/service-requests`; `/admin/care-types`; `/admin/service-types`; `/admin/customer-accounts`; `/settings/payment` | Điều hướng + phân quyền đúng |
| 8 | Portal: `_PortalLayout`, `PortalController` + các controller con, đăng ký/đăng nhập/duyệt, hợp đồng, yêu cầu, phản hồi, hồ sơ | Hai phiên nhân viên/khách chạy song song |
| 9 | Siết `[Authorize(Roles = ...)]` cho toàn bộ controller nhân viên; cấu hình cookie để khách vào `/portal` | Role Customer không vào được trang nhân viên |
| 10 | Resource key VI/EN cho mọi chuỗi mới; kiểm tra định dạng tiền/ngày, dark theme, responsive | `LocalizationTests` + xem tay 2 ngôn ngữ |
| 11 | Test trên SQL Server thật + `dotnet test`; ghi `test-results.md`, `bug-report.md`, `report.md` | Case ID bên dưới |
| 12 | Cập nhật `schema.md`, `docs/design.md` (mục 6.6-6.8, 6.10, 6.12, 6.13, 4, 5) và `AGENTS.md` nếu cần | Tài liệu khớp code |

## 2. File dự kiến chạm

### 2.1. Database

| File | Thay đổi |
|---|---|
| `database/01_CreateTables.sql` | Bảng `CARE_TYPE`, `SERVICE_TYPE`, `SERVICE_REQUEST`, `CUSTOMER_ACCOUNT`, `BANK`, `COMPANY_BANK_ACCOUNT`, `INVOICE`, `PAYMENT`, `CONTRACT_EVENT`; cột thuế + trạng thái; FK/CHECK/index |
| `database/02_Function_View_Proc_Trigger.sql` | Trigger thuế, trigger điểm hài lòng, view thuế, procedure quy trình + danh mục + yêu cầu dịch vụ + tài khoản khách; trigger audit mới (nếu cần) |
| `database/03_SampleData.sql` | Thuế sản phẩm, danh mục mẫu, ngân hàng, tài khoản công ty, hợp đồng ở nhiều trạng thái, tài khoản khách demo (hash do `PasswordHasher` sinh) |
| `database/04_CreateAppUser.sql` | Không đổi (role `role_Manager` đã có `SELECT/INSERT/UPDATE/DELETE/EXECUTE` trên schema `dbo`) |
| `.agents/skills/ccm-database/references/schema.md` | Bảng/cột/procedure/mã lỗi mới |

### 2.2. Ứng dụng

| Nhóm | File |
|---|---|
| Hằng số / tiện ích | `Helpers/WorkConstants.cs`, `Helpers/Utils.cs` |
| EF | `Models/EF/ApplicationDbContext.cs` (scaffold lại), `Models/EF/ApplicationDbContext.Custom.cs`, `Models/Entities/*` (scaffold) |
| ViewModels | `ContractFormViewModel.cs`, `ContractListViewModel.cs`, `ContractDetailViewModel.cs`, thêm `InvoiceViewModels.cs`, `PaymentViewModels.cs`, `ServiceRequestViewModels.cs`, `PortalViewModels.cs`, `CareTypeViewModels.cs`, `ServiceTypeViewModels.cs`, `CustomerAccountViewModels.cs`, `BankAccountViewModels.cs` |
| Services | `IContractService/ContractService` (sửa), thêm `IInvoiceService`, `IPaymentService`, `IVietQrService`, `ICareTypeService`, `IServiceTypeService`, `IServiceRequestService`, `ICustomerAccountService`, `IPaymentProofService` |
| Controllers | `ContractsController` (sửa), mới: `ServiceRequestsController`, `AdminCareTypesController`, `AdminServiceTypesController`, `AdminCustomerAccountsController`, `PaymentSettingsController`, `PaymentProofController`, `Portal/PortalAccountController`, `Portal/PortalHomeController`, `Portal/PortalContractsController`, `Portal/PortalRequestsController`, `Portal/PortalFeedbacksController`, `Portal/PortalProfileController` |
| Views staff | `Views/Contracts/*` (thuế, nút quy trình, timeline, dialog từ chối), `Views/ServiceRequests/*`, `Views/Settings/Payment.cshtml`, `Views/Admin/CareTypes*.cshtml`, `Views/Admin/ServiceTypes*.cshtml`, `Views/Admin/CustomerAccounts*.cshtml` |
| Views portal | `Views/Shared/_PortalLayout.cshtml`, `Views/Portal/**` (partial theo từng khối: filter, table, form, invoice, qr, upload) |
| JS/CSS | `wwwroot/js/portal.js` (upload, toast), `wwwroot/lib/qrcode/qrcode.min.js` (vendored), `site.css` bổ sung class portal/QR/timeline (dùng biến màu, không hard-code) |
| Cấu hình | `Program.cs` (DI service mới, cookie/redirect cho portal), `appsettings*.json` nếu cần đường dẫn lưu minh chứng |
| Resource | `Resources/SharedResource.resx`, `Resources/SharedResource.en.resx` |
| Lưu tệp | `src/CcmWeb/App_Data/payment-proofs/` (tạo runtime, `.gitignore` nội dung) |

### 2.3. Kiểm thử

| File | Nội dung |
|---|---|
| `tests/CcmWeb.Tests/VietQrTests.cs` | Chuỗi EMVCo đúng định dạng, CRC, số tiền/nội dung, thiếu cấu hình |
| `tests/CcmWeb.Tests/TaxRulesTests.cs` | Làm tròn từng dòng, tổng, thuế suất biên 0/100 |
| `tests/CcmWeb.Tests/ContractWorkflowTests.cs` | Ma trận chuyển trạng thái hợp lệ/không hợp lệ |
| `tests/CcmWeb.Tests/ContractDatabaseTests.cs` (sửa) | Bỏ kỳ vọng `Pending`, thêm `Draft`/`Sent` |
| `tests/CcmWeb.Tests/ServiceRequestTests.cs` | Quy tắc trạng thái, quyền sở hữu |
| `tests/CcmWeb.Tests/CustomerAccountTests.cs` | Duyệt/khóa, trùng username/email |
| `tests/CcmWeb.Tests/AdminDatabaseTests.cs`, `TriggerWriteTests.cs` | Cập nhật cột thuế/trạng thái mới |

## 3. Chi tiết kỹ thuật đáng chú ý

### 3.1. Thuế

- Giá niêm yết `PRODUCT_SERVICE.UnitPrice` là giá chưa thuế. Khi lập hợp đồng, mỗi dòng lưu
  `TaxRate` hiện hành của sản phẩm; sửa thuế sau này không làm đổi hợp đồng cũ.
- Công thức trong trigger:
  - `LineSubTotal = Quantity * UnitPrice`
  - `LineTaxAmount = ROUND(LineSubTotal * TaxRate / 100, 0)` (VND, làm tròn từng dòng)
  - `SubTotal = SUM(LineSubTotal)`, `TaxAmount = SUM(LineTaxAmount)`, `TotalValue = SubTotal + TaxAmount`
- `fn_CustomerContractTotal` đổi sang `SUM(SubTotal)` để hạng khách không bị đẩy lên bởi thuế.
- `sp_MonthlyRevenue` trả thêm `SubTotal`, `TaxAmount`; cột `Revenue` giữ nghĩa tổng đã gồm thuế để
  dashboard cũ không đổi nghĩa. ViewModel báo cáo thêm 3 cột và dòng tổng.

### 3.2. Trạng thái và procedure

- Không cho sửa `Status` trực tiếp từ EF ở bất kỳ đâu; mọi thay đổi qua procedure.
- Mỗi procedure kiểm tra trạng thái nguồn, ghi `CONTRACT_EVENT`, và trả lỗi 50016/50017 khi sai.
- `sp_RespondContract` nhận `@Accept BIT`, `@Reason NVARCHAR(500)`; từ chối bắt buộc có lý do (50017).
- `sp_IssueInvoice` sinh `InvoiceNo` dạng `INV-yyyyMMdd-####` trong transaction, dùng bảng đếm hoặc
  `MAX` có khóa; chống trùng bằng unique index.
- `sp_ConfirmPayment` đặt `SignDate` = ngày xác nhận (doanh thu tính đúng tháng hoàn tất).

### 3.3. QR VietQR

- `VietQrService.BuildPayload(bankBin, accountNumber, amount, content)` trả chuỗi EMVCo:
  `000201` + `010212` + trường 38 (NAPAS 247, BIN + số TK) + `5303704` + `54{amount}` + `5802VN`
  + `62{content}` + `6304{CRC16-CCITT}`.
- QR được vẽ ở client bằng `qrcode.min.js` (vendored). Trang vẫn hiển thị đầy đủ ngân hàng, số TK,
  chủ TK, số tiền, nội dung dạng chữ để khách chuyển khoản tay nếu QR lỗi.
- Nếu chưa cấu hình tài khoản công ty: không phát hành hóa đơn (50028) và Quản lý thấy cảnh báo ở
  `/settings/payment`.

### 3.4. Tệp minh chứng

- Chỉ nhận `.jpg`, `.jpeg`, `.png`, `.pdf`; kiểm tra magic bytes; tối đa 5 MB; tên tệp sinh ngẫu nhiên,
  không dùng tên gốc để tránh path traversal.
- `PaymentProofController` (`[Authorize]`) chỉ trả tệp khi người gọi là nhân viên hoặc đúng
  `CustomerID` của hóa đơn; trả `404` cho mọi trường hợp khác (không tiết lộ tồn tại).
- Không ghi log nội dung tệp; xóa tệp khi hóa đơn bị hủy (ghi nhận trong bug/report nếu chưa làm).

### 3.5. Đăng nhập khách

- Dùng chung cookie scheme; claim: `NameIdentifier = customerAccountId`, `Name = username`,
  `Role = Customer`, `customerId`, `customerName`.
- `SessionContextInterceptor` chỉ đặt `EmployeeID` khi claim có `employeeId`; với khách thì bỏ qua
  (không ghi đè context cũ — interceptor mở connection mới nên context mặc định NULL).
- `/portal/login` kiểm tra `CUSTOMER_ACCOUNT` (`IsApproved = 1`, `IsActive = 1`), dùng `PasswordHasher`.
- `/login` của nhân viên giữ nguyên; thêm liên kết "Dành cho khách hàng".
- Đăng xuất dùng chung `/logout` (POST) và quay về trang phù hợp theo role.

### 3.6. Phân quyền

- Thêm `WorkConstants.Roles.Customer`; mọi controller nhân viên đổi `[Authorize]` trần thành
  `[Authorize(Roles = Manager,Sales,Support)]`.
- Portal controller: `[Authorize(Roles = Customer)]` + kiểm tra `customerId` claim ở từng action/service.
- Menu `_Layout` giữ nguyên cho nhân viên; `_PortalLayout` là layout riêng, không render menu admin.

## 4. Test case dự kiến (ghi vào `test-results.md`)

Môi trường: SQL Server thật, DB `CustomerCareDB_Test` nạp lại từ 5 file; app chạy Development.

### 4.1. Database / nghiệp vụ

| ID | Nội dung | Kỳ vọng |
|---|---|---|
| TX-01 | Thêm hợp đồng 2 dòng, thuế 10% và 8% | `SubTotal`, `TaxAmount`, `TotalValue` đúng, làm tròn từng dòng |
| TX-02 | Sửa/xóa dòng chi tiết | Ba con số tính lại đúng |
| TX-03 | Thuế suất 0% và 100% | Không lỗi, công thức đúng |
| TX-04 | Khách có hợp đồng 19.999.999 trước thuế / 22.000.000 sau thuế | Tier theo ngưỡng **trước thuế** |
| TX-05 | `sp_MonthlyRevenue` | Tách tạm tính/thuế/tổng khớp dữ liệu |
| WF-01 | `Draft → Sent` | `SentDate` có, event `Sent` |
| WF-02 | `Sent → AwaitingPayment` (đồng ý) | `RespondedDate`, event `Accepted` |
| WF-03 | `Sent → Rejected` không lý do | Lỗi 50017, trạng thái không đổi |
| WF-04 | `Sent → Rejected` có lý do | Trạng thái `Rejected`, lý do lưu |
| WF-05 | Gửi lại hợp đồng đã `Sent` | Lỗi 50016 |
| WF-06 | Phát hành hóa đơn khi chưa `AwaitingPayment` | Lỗi 50016 |
| WF-07 | Phát hành 2 hóa đơn mở cùng hợp đồng | Lỗi 50019 (unique index) |
| WF-08 | Gửi minh chứng khi chưa có hóa đơn | Lỗi 50016/50018 |
| WF-09 | Xác nhận thanh toán | Hợp đồng `Active`, hóa đơn `Paid`, `SignDate` = hôm nay, event |
| WF-10 | Từ chối thanh toán | Về `AwaitingPayment`, lý do lưu, khách gửi lại được |
| WF-11 | Hủy ở `Draft`/`Sent`/`AwaitingPayment`/`PaymentSubmitted` | `Cancelled`, có lý do |
| WF-12 | Gia hạn khi `Draft`/`Sent` | Lỗi 50014/50016 |
| WF-13 | `sp_ExpireContracts` | Chỉ `Active` quá hạn thành `Expired` |
| CT-01 | Thêm loại chăm sóc mới, dùng trong form | Dropdown có, lưu được |
| CT-02 | Loại không `RequiresSurvey` mà nhập điểm | Lỗi 50025 (trigger) |
| CT-03 | Loại `RequiresSurvey` nhập điểm 1-5 | Lưu được; điểm 6 bị CHECK chặn |
| CT-04 | Khóa loại đang được dùng | Báo lỗi thân thiện, dữ liệu cũ giữ nguyên |
| SR-01 | Khách tạo yêu cầu theo loại đang dùng | `New`, đúng khách |
| SR-02 | Nhân viên phân công | `InProgress`, có người xử lý |
| SR-03 | Hoàn tất không có phản hồi | Cho phép (hoặc theo quyết định ghi trong requirements) |
| SR-04 | Khách gửi phản hồi gắn yêu cầu của người khác | Bị từ chối, không lộ dữ liệu |
| CA-01 | Đăng ký bằng email đã thuộc khách hàng có sẵn | Bị **chặn** với thông báo 50031, không tạo tài khoản/khách mới |
| CA-02 | Đăng ký email mới | Tạo `CUSTOMER` mới, `Source = Website`, chờ duyệt |
| CA-03 | Đăng nhập khi chưa duyệt / bị khóa | Lỗi thân thiện, không vào portal |
| CA-04 | Duyệt / từ chối / khóa | Trạng thái đúng, khách bị chặn ngay |
| CA-05 | Trùng username | Lỗi 50030 |
| CA-06 | Quản lý tạo tài khoản cho khách cũ | Tài khoản duyệt ngay, đăng nhập được, gắn đúng khách |

### 4.2. Bảo mật

| ID | Nội dung | Kỳ vọng |
|---|---|---|
| SEC-01 | Khách A mở `/portal/contracts/{id}` của khách B | 404/403, không lộ dữ liệu |
| SEC-02 | Khách gọi thẳng POST xác nhận hợp đồng của người khác | Bị chặn |
| SEC-03 | Khách mở `/customers`, `/contracts`, `/admin/...` | 403 |
| SEC-04 | Tải minh chứng khi không sở hữu / không phải nhân viên | 404 |
| SEC-05 | Upload file `.exe` hoặc > 5 MB | Bị chặn, thông báo rõ |
| SEC-06 | Sales gọi xác nhận thanh toán | 403 |
| SEC-07 | Support gọi phát hành hóa đơn | 403 |

### 4.3. UI / tích hợp

| ID | Nội dung | Kỳ vọng |
|---|---|---|
| UI-01 | Nhân viên lập → gửi; khách nhận thấy hợp đồng | Hai phiên đồng bộ |
| UI-02 | Khách từ chối có lý do; nhân viên thấy lý do + timeline | Đúng |
| UI-03 | Khách đồng ý; nhân viên phát hành hóa đơn | Hóa đơn + QR hiện |
| UI-04 | Khách quét QR (kiểm tra chuỗi), tải minh chứng | Tệp lưu, trạng thái `PaymentSubmitted` |
| UI-05 | Quản lý xem minh chứng, xác nhận | Hợp đồng `Active`, báo cáo doanh thu tăng |
| UI-06 | Từ chối thanh toán | Khách thấy lý do, gửi lại được |
| UI-07 | Portal responsive < 768px, dark theme, EN/VI | Không tràn, không hard-code màu |
| UI-08 | Toast/alert đúng quy ước, không `alert()` native | Đúng |
| UI-09 | Báo cáo doanh thu 3 cột + xuất CSV | Đúng số, đúng định dạng |
| UI-10 | Form chăm sóc đổi theo loại (ô điểm 1-5) | Đúng |

### 4.4. Unit test

- `VietQrTests`: CRC, độ dài trường, escape nội dung, số tiền 0/âm, thiếu BIN.
- `TaxRulesTests`: làm tròn, tổng nhiều dòng.
- `ContractWorkflowTests`: ma trận trạng thái.
- `CustomerAccountTests`: chuẩn hóa username/email, trạng thái duyệt.
- Chạy lại toàn bộ test cũ; sửa các test còn kỳ vọng `Pending`/`TotalValue` cũ.

## 5. Rủi ro và cách giảm

| Rủi ro | Cách xử lý |
|---|---|
| File 01 xóa DB dev | Ghi rõ ở bước 0; nếu cần giữ dữ liệu thì làm script ALTER riêng trước |
| Phá vỡ hợp đồng cũ vì bỏ `Pending` | Cập nhật toàn bộ `WorkConstants`, view, procedure, test; seed dữ liệu mẫu dùng trạng thái mới |
| Trigger thuế làm sai số do làm tròn | Làm tròn từng dòng, test biên (0%, 8%, 10%, số lẻ) |
| Lộ minh chứng thanh toán | Lưu ngoài wwwroot + action kiểm quyền + test SEC-04 |
| Khách tự đăng ký chiếm tài khoản khách khác | Chặn khi email đã thuộc khách có sẵn (50031); khách cũ do Quản lý cấp tài khoản; ghi rõ giới hạn demo |
| QR sai chuỗi | Unit test CRC + đối chiếu thủ công với một ứng dụng ngân hàng ở chế độ thử |
| Scope quá lớn | Chia 4 giai đoạn, dừng báo cáo sau mỗi giai đoạn; không nhận thêm việc ngoài requirements |

## 6. Sau khi được duyệt

Mình bắt đầu GĐ1 (SQL thuế + trạng thái + procedure), báo lại kết quả chạy SQL trước khi chuyển sang
Service/UI. Không commit Git trừ khi bạn yêu cầu.
