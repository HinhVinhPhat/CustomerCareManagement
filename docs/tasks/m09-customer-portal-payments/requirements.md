# M09 - Cổng khách hàng, thuế và thanh toán hợp đồng

Trạng thái: **chờ duyệt** (chưa code). Tài liệu tham chiếu: `docs/design.md` mục 2, 4, 5, 6.6-6.8,
6.10-6.12; `.agents/skills/ccm-workflow`, `ccm-database` (`references/schema.md`), `ccm-mvc-architecture`,
`ccm-auth-security`, `ccm-web-ui`, `ccm-language`.

Đây là module lớn, chia **4 giai đoạn** triển khai tuần tự trong cùng một lần duyệt. Mỗi giai đoạn
phải chạy được và có test case riêng; chỉ test một lượt ở cuối module (theo `ccm-workflow`).

## 1. Mục tiêu

1. Hợp đồng có **thuế VAT** rõ ràng (tạm tính / thuế / tổng), báo cáo doanh thu tách được ba con số.
2. Hợp đồng đi theo **quy trình duyệt của khách**: công ty lập và gửi → khách đồng ý hoặc từ chối
   (kèm lý do) → công ty phát hành hóa đơn kèm QR → khách chuyển khoản và gửi minh chứng → quản lý
   xác nhận → hợp đồng hoàn tất (`Active`).
3. **Cổng khách hàng** riêng: khách tự đăng ký, quản lý duyệt tài khoản, khách đăng nhập để xem hợp
   đồng, xác nhận/từ chối, tải minh chứng, gửi yêu cầu dịch vụ và phản hồi.
4. Quản lý **tự cấu hình danh mục**: loại chăm sóc khách hàng, loại yêu cầu dịch vụ, ngân hàng và tài
   khoản công ty dùng để tạo QR.
5. Thanh toán **không cần API ngân hàng**: QR theo chuẩn VietQR/EMVCo dựng tại local, xác nhận thanh
   toán là thao tác thủ công của quản lý sau khi xem minh chứng.

## 2. Phạm vi theo giai đoạn

### GĐ1 - Thuế và vòng đời hợp đồng (phía nhân viên)

| # | Chức năng |
|---|---|
| 1 | `PRODUCT_SERVICE.TaxRate` (0-100, mặc định 10) và thuế suất được **chụp lại** vào từng dòng hợp đồng khi lập |
| 2 | `CONTRACT.SubTotal`, `CONTRACT.TaxAmount`, `TotalValue = SubTotal + TaxAmount`, tất cả do trigger tính |
| 3 | Bộ trạng thái mới: `Draft` → `Sent` → (`Rejected` \| `AwaitingPayment` → `PaymentSubmitted` → `Active`), cộng `Expired`, `Cancelled` |
| 4 | Procedure mới: gửi hợp đồng, khách phản hồi, phát hành hóa đơn, gửi minh chứng, xác nhận/từ chối thanh toán; mỗi bước ghi `CONTRACT_EVENT` |
| 5 | Màn hình hợp đồng: nút Gửi khách, Phát hành hóa đơn, Xác nhận thanh toán, Từ chối thanh toán; timeline sự kiện; dialog từ chối có lý do |
| 6 | Báo cáo doanh thu và dashboard hiển thị tách Tạm tính / Thuế / Tổng; hạng khách (Tier) tính trên **tạm tính trước thuế** |

### GĐ2 - Hóa đơn, QR và minh chứng thanh toán

| # | Chức năng |
|---|---|
| 7 | Bảng `BANK` (danh mục ngân hàng + mã BIN NAPAS) và `COMPANY_BANK_ACCOUNT` (số tài khoản công ty) |
| 8 | Trang `/settings/payment` (Quản lý): chọn ngân hàng mặc định, thêm/sửa/khóa tài khoản công ty |
| 9 | Sinh chuỗi VietQR/EMVCo tại server (số tiền, nội dung = số hóa đơn), vẽ QR ở trình duyệt bằng thư viện JS nội bộ; kèm thông tin chuyển khoản dạng chữ để đối chiếu |
| 10 | Hóa đơn `INVOICE` sinh số tự động, có hạn thanh toán; `PAYMENT` lưu minh chứng (ảnh/PDF ≤ 5 MB), trạng thái Submitted/Confirmed/Rejected |
| 11 | Tệp minh chứng lưu **ngoài wwwroot**, chỉ phục vụ qua action có kiểm tra quyền (khách sở hữu hóa đơn hoặc nhân viên) |
| 12 | Quản lý xem minh chứng, xác nhận (hợp đồng → `Active`, hóa đơn → `Paid`) hoặc từ chối kèm lý do (hợp đồng → `AwaitingPayment`) |

### GĐ3 - Danh mục cấu hình

| # | Chức năng |
|---|---|
| 13 | `CARE_TYPE` (tên, có bắt buộc điểm hài lòng hay không, đang dùng, thứ tự); thay CHECK cứng bằng FK + trigger kiểm tra điểm hài lòng |
| 14 | Trang `/admin/care-types` (Quản lý): thêm/sửa/khóa loại; form chăm sóc đọc danh mục động; loại có `RequiresSurvey` mới hiện ô điểm 1-5 |
| 15 | `SERVICE_TYPE` (loại yêu cầu dịch vụ công ty cung cấp) và trang `/admin/service-types` (Quản lý) |
| 16 | Trang `/service-requests` cho nhân viên: danh sách, lọc, chi tiết, phân công, đổi trạng thái, phản hồi khách |

### GĐ4 - Cổng khách hàng

| # | Chức năng |
|---|---|
| 17 | `CUSTOMER_ACCOUNT` + `/portal/register` (tự đăng ký, **chặn nếu email đã thuộc khách hàng có sẵn**) + `/admin/customer-accounts` (Quản lý duyệt/từ chối/khóa, và **tạo tài khoản cho khách cũ**) |
| 18 | `/portal/login` riêng cho khách; một cookie đăng nhập chung với claim `role=Customer` và `customerId`; mọi trang nhân viên khóa role Customer |
| 19 | `_PortalLayout` riêng (sidebar Tổng quan, Hợp đồng, Yêu cầu dịch vụ, Phản hồi, Hồ sơ) + switch ngôn ngữ/sáng tối dùng chung |
| 20 | `/portal`: tổng quan hợp đồng đang hiệu lực, hóa đơn chờ thanh toán, yêu cầu/phản hồi đang mở |
| 21 | `/portal/contracts`, `/portal/contracts/{id}`: xem chi tiết + thuế, **Đồng ý** hoặc **Từ chối kèm lý do** khi `Sent`; xem hóa đơn + QR và tải minh chứng khi `AwaitingPayment` |
| 22 | `/portal/requests`: gửi yêu cầu theo `SERVICE_TYPE` đang dùng, xem trạng thái, hủy khi còn `New` |
| 23 | `/portal/feedbacks`: gửi phản hồi dịch vụ, gắn với một yêu cầu dịch vụ (hoặc hợp đồng) đã có |
| 24 | `/portal/profile`: xem thông tin, đổi mật khẩu |

## 3. Quy trình hợp đồng (nguồn sự thật là database)

```
[Nhân viên] lập Draft
      │ sp_SendContract
      ▼
    Sent ──sp_RespondContract(accept=0, reason)──► Rejected (kết thúc)
      │
      │ sp_RespondContract(accept=1)
      ▼
 AwaitingPayment ──sp_IssueInvoice──► (hóa đơn Issued + QR)
      │
      │ khách sp_SubmitPayment(minh chứng)
      ▼
 PaymentSubmitted
      ├── sp_ConfirmPayment ──► Active (SignDate = ngày xác nhận, hóa đơn Paid, CompletedDate)
      └── sp_RejectPayment(reason) ──► AwaitingPayment (khách gửi lại)
```

- Chỉ `Active`/`Expired` mới tính doanh thu và hạng khách (giữ như hiện tại).
- `Expired` do `sp_ExpireContracts` (BackgroundService) như cũ.
- Hủy được ở `Draft`, `Sent`, `AwaitingPayment`, `PaymentSubmitted` (Quản lý/Sales, có lý do).
- Gia hạn chỉ ở `Active`/`Expired` như cũ.
- Mọi bước ghi một dòng `CONTRACT_EVENT` (ai làm, lúc nào, ghi chú) để hiển thị timeline; `AUDIT_LOG`
  vẫn giữ nguyên vai trò nhật ký hệ thống.

## 4. Thay đổi database (nâng lên "version 3", vẫn 5 file)

### 4.1. Bảng mới

| Bảng | Cột chính | Ghi chú |
|---|---|---|
| `CARE_TYPE` | `CareTypeID`, `TypeName` (unique), `RequiresSurvey`, `IsActive`, `SortOrder` | Thay CHECK cứng của `CARE.CareType` |
| `SERVICE_TYPE` | `ServiceTypeID`, `TypeName` (unique), `Description`, `IsActive`, `SortOrder` | Danh mục công ty xác lập |
| `SERVICE_REQUEST` | `RequestID`, `CustomerID`, `ServiceTypeID`, `ContractID?`, `Title`, `Content`, `Priority`, `Status`, `CreatedTime`, `AssignedEmployeeID?`, `CompletedDate?`, `Response?` | Status: New / InProgress / Completed / Cancelled |
| `CUSTOMER_ACCOUNT` | `CustomerAccountID`, `CustomerID`, `Username` (unique), `PasswordHash`, `Email`, `IsApproved`, `IsActive`, `CreatedDate`, `ApprovedByEmployeeID?`, `ApprovedDate?`, `RejectReason?`, `LastLoginTime?` | Một tài khoản / một khách |
| `BANK` | `BankBin` (PK, 6 số), `BankName`, `ShortName`, `IsActive` | Seed ~20-30 ngân hàng Việt Nam |
| `COMPANY_BANK_ACCOUNT` | `AccountID`, `BankBin`, `AccountNumber`, `AccountHolder`, `IsDefault`, `IsActive` | Chỉ một tài khoản mặc định (filtered unique index) |
| `INVOICE` | `InvoiceID`, `InvoiceNo` (unique), `ContractID`, `IssuedDate`, `DueDate`, `SubTotal`, `TaxAmount`, `TotalAmount`, `Status`, `Note`, `IssuedByEmployeeID` | Status: Issued / Paid / Void; một hóa đơn `Issued` trên mỗi hợp đồng |
| `PAYMENT` | `PaymentID`, `InvoiceID`, `Amount`, `Method`, `Reference`, `ProofFilePath`, `ProofFileName`, `SubmittedTime`, `Status`, `ConfirmedByEmployeeID?`, `ConfirmedTime?`, `RejectReason?` | Status: Submitted / Confirmed / Rejected |
| `CONTRACT_EVENT` | `EventID`, `ContractID`, `EventTime`, `EventType`, `ActorType`, `ActorEmployeeID?`, `ActorCustomerID?`, `Detail` | Timeline của hợp đồng |

### 4.2. Cột thêm / sửa

- `PRODUCT_SERVICE`: `TaxRate DECIMAL(5,2) NOT NULL DEFAULT 10` (CHECK 0-100).
- `CONTRACT_DETAIL`: `TaxRate DECIMAL(5,2) NOT NULL` (thuế suất chụp tại thời điểm lập).
- `CONTRACT`: `SubTotal`, `TaxAmount` (trigger sở hữu); `SentDate`, `RespondedDate`, `RejectReason`,
  `CompletedDate`; `Status` mở rộng; bỏ `Pending`.
- `FEEDBACK`: `ServiceRequestID INT NULL` (FK) để phản hồi gắn với yêu cầu dịch vụ.
- `CARE`: bỏ `CHK_Care_Type` và `CHK_Care_SatisfactionScore`; thêm FK `CareType` → `CARE_TYPE(TypeName)`
  `ON UPDATE CASCADE`; trigger mới kiểm tra "chỉ loại RequiresSurvey mới có điểm hài lòng" và ngược lại
  điểm vẫn phải 1-5.
- `AUDIT_LOG`: giữ nguyên cấu trúc. Hành động của khách ghi `EmployeeID = NULL` và mô tả trong `Detail`,
  hoặc dựa vào `CONTRACT_EVENT` / `SERVICE_REQUEST` (không thêm cột).

### 4.3. Trigger / view / procedure

| Đối tượng | Thay đổi |
|---|---|
| `trg_ContractDetail_UpdateTotal` | Tính `SubTotal`, `TaxAmount` (làm tròn từng dòng), `TotalValue` |
| `fn_CustomerContractTotal` | Dùng `SUM(SubTotal)` (hạng khách trước thuế) |
| `vw_ContractInfo`, `vw_ContractDetail` | Thêm tạm tính / thuế / tổng; `vw_ContractDetail` thêm `TaxRate`, `TaxAmount` |
| `vw_CustomerRevenue`, `sp_MonthlyRevenue` | Tách `SubTotal`, `TaxAmount`, `Revenue` (gồm thuế) |
| `sp_DashboardSummary` | Thêm doanh thu trước thuế / tiền thuế trong năm (giữ `RevenueThisYear` = tổng) |
| `sp_AddContract` | Mặc định `Draft`; chấp nhận `Draft` (và `Active` cho dữ liệu mẫu/di trú) |
| `sp_SendContract` | `Draft` → `Sent`, ghi `SentDate`, `CONTRACT_EVENT` |
| `sp_RespondContract` | `Sent` → `AwaitingPayment` (đồng ý) hoặc `Rejected` (kèm lý do), ghi `RespondedDate` |
| `sp_IssueInvoice` | Chỉ `AwaitingPayment`; sinh `InvoiceNo`, chép tạm tính/thuế/tổng; ghi event |
| `sp_SubmitPayment` | Chỉ khi có hóa đơn `Issued` và hợp đồng `AwaitingPayment`; lưu minh chứng; → `PaymentSubmitted` |
| `sp_ConfirmPayment` | `PaymentSubmitted` → `Active`; hóa đơn `Paid`; `SignDate` = ngày xác nhận; `CompletedDate` |
| `sp_RejectPayment` | `PaymentSubmitted` → `AwaitingPayment`, ghi lý do vào `PAYMENT` + event |
| `sp_CancelContract`, `sp_RenewContract`, `sp_ExpireContracts` | Cập nhật theo bộ trạng thái mới |
| `sp_SignContract` | **Ngưng dùng** trong UI (giữ procedure 1 phiên bản để không vỡ dữ liệu cũ, ghi chú deprecated) |
| `sp_AssignFeedback` / `sp_UpdateFeedbackStatus` | Không đổi |
| Procedure mới cho yêu cầu dịch vụ | `sp_AssignServiceRequest`, `sp_UpdateServiceRequestStatus` |
| Procedure mới cho tài khoản khách | `sp_ApproveCustomerAccount`, `sp_SetCustomerAccountStatus` |

### 4.4. Mã lỗi mới (50016-50030)

Bảng mã đầy đủ được ghi vào `.agents/skills/ccm-database/references/schema.md` và
`Utils.TranslateSqlError` + hai file `.resx`. Dự kiến:

| Mã | Nghĩa |
|---|---|
| 50016 | Hợp đồng không cho phép thao tác ở trạng thái hiện tại |
| 50017 | Chuyển trạng thái hợp đồng không hợp lệ |
| 50018 | Hóa đơn không tồn tại |
| 50019 | Hợp đồng đã có hóa đơn đang mở |
| 50020 | Thanh toán không tồn tại |
| 50021 | Thanh toán không ở trạng thái chờ xác nhận |
| 50022 | Tài khoản khách hàng không hợp lệ / chưa duyệt / bị khóa |
| 50023 | Yêu cầu dịch vụ không tồn tại |
| 50024 | Trạng thái yêu cầu dịch vụ không hợp lệ |
| 50025 | Loại chăm sóc không cho phép điểm hài lòng (hoặc ngược lại) |
| 50026 | Loại chăm sóc không tồn tại / đang được dùng |
| 50027 | Loại yêu cầu dịch vụ không tồn tại / đang được dùng |
| 50028 | Chưa cấu hình tài khoản ngân hàng công ty |
| 50029 | Số tiền thanh toán không hợp lệ |
| 50030 | Tài khoản khách hàng đã tồn tại (username/email) |
| 50031 | Email đã thuộc một khách hàng có sẵn — không cho tự đăng ký, phải liên hệ công ty |

## 5. Màn hình và quyền

### 5.1. Nhân viên (menu hiện có + mục mới)

| Màn hình / hành động | Manager | Sales | Support |
|---|---|---|---|
| Hợp đồng: xem | X | X | X |
| Hợp đồng: lập, gửi khách, phát hành hóa đơn, hủy, gia hạn | X | X | – |
| Hợp đồng: xác nhận / từ chối thanh toán | X | – | – |
| `/settings/payment` (ngân hàng, tài khoản công ty) | X | – | – |
| `/admin/care-types`, `/admin/service-types` | X | – | – |
| `/admin/customer-accounts` (duyệt/từ chối/khóa tài khoản khách, tạo tài khoản cho khách cũ) | X | – | – |
| `/service-requests`: xem | X | X | X |
| `/service-requests`: phân công, đổi trạng thái, phản hồi | X | – | X |
| Báo cáo doanh thu | X | X | – |

### 5.2. Khách hàng (chỉ dữ liệu của mình)

| Trang | Quyền |
|---|---|
| `/portal`, `/portal/contracts`, `/portal/contracts/{id}` | Chỉ hợp đồng của `customerId` trong claim |
| Đồng ý / từ chối | Chỉ khi hợp đồng `Sent` và thuộc về khách |
| Xem hóa đơn, QR, tải minh chứng | Chỉ khi hợp đồng `AwaitingPayment`, hóa đơn `Issued` |
| `/portal/requests`, tạo, hủy | Chỉ yêu cầu của mình, hủy khi `New` |
| `/portal/feedbacks`, tạo | Chỉ phản hồi của mình; yêu cầu dịch vụ phải thuộc về mình |
| `/portal/profile` | Chỉ tài khoản của mình |

Bảo vệ: mọi action của cổng khách phải kiểm tra `CustomerID` từ claim, không nhận từ form/URL. Các
controller nhân viên đang dùng `[Authorize]` trần (`Customers`, `Care`, `Contacts`, `Contracts`,
`Reports`, `AdminProducts`, `Profile`, `Home`) sẽ được đổi sang bộ role tường minh để role `Customer`
không vào được.

## 6. Quyết định đã chốt với người dùng

1. **Tài khoản khách:** khách **tự đăng ký**, Quản lý duyệt trước khi dùng.
2. **Thuế:** thuế suất riêng từng sản phẩm, giá niêm yết là giá **chưa thuế**, thuế suất được chụp vào
   dòng hợp đồng.
3. **Trạng thái:** **mở rộng** `CONTRACT.Status` (không dùng bảng lịch sử song song).
4. **Hạng khách:** tính trên **tạm tính trước thuế**; doanh thu báo cáo **gồm thuế** và hiển thị tách.
5. **QR:** dựng chuỗi **VietQR/EMVCo tại local**, vẽ QR phía trình duyệt, không gọi API ngân hàng.

## 7. Giả định cần bạn xác nhận (ghi rõ để không tự quyết)

1. **Đăng ký tài khoản:** không có email/SMS thật để xác minh.
   - Nếu email **đã thuộc một `CUSTOMER` có sẵn** (kể cả khách đó đã có tài khoản hay chưa), hệ thống
     **chặn đăng ký** với thông báo "Email này đã thuộc về khách hàng của công ty. Vui lòng liên hệ
     công ty để được cấp tài khoản." (mã 50031). Không tự gắn tài khoản vào khách cũ.
   - Nếu email chưa tồn tại, đăng ký tạo một `CUSTOMER` mới với `Source = 'Website'` ở trạng thái chờ
     Quản lý duyệt.
   - Khách cũ được cấp tài khoản bởi **Quản lý** tại `/admin/customer-accounts`: chọn khách hàng có sẵn,
     đặt username + mật khẩu ban đầu; tài khoản này được duyệt ngay (không cần chờ).
   - Đây là giới hạn demo, không phải xác thực danh tính thật.
2. **Thư viện QR:** cần thêm **một file JS qrcode (MIT) vendored** vào `wwwroot/lib/qrcode/` để vẽ QR
   tại trình duyệt (không thêm NuGet, không gọi mạng). Nếu bạn không muốn thêm thư viện, phương án
   thay thế là chỉ hiển thị chuỗi chuyển khoản dạng chữ.
3. **Nơi lưu minh chứng:** `src/CcmWeb/App_Data/payment-proofs/` (ngoài `wwwroot`), phục vụ qua action
   có kiểm tra quyền; không lưu vào database.
4. **Mất dữ liệu khi chạy lại SQL:** file `01_CreateTables.sql` vẫn `DROP DATABASE` như hiện tại. Chạy
   lại bộ SQL để lấy schema mới sẽ **xóa dữ liệu dev hiện có** (đúng cơ chế sẵn có của repo). Nếu bạn
   cần giữ dữ liệu, mình phải viết thêm script `ALTER` riêng — nói rõ trước khi triển khai.
5. **Số hóa đơn:** `INV-yyyyMMdd-####` sinh trong procedure, không cho sửa tay.
6. **Một khách một tài khoản**, một hợp đồng chỉ có **một hóa đơn đang mở** tại một thời điểm.
7. **Hủy hợp đồng** vẫn giữ nguyên quy tắc cũ: không xóa cứng, chỉ đổi trạng thái + lý do.

## 8. Ngoài phạm vi (không làm nếu không được duyệt thêm)

- Gửi email/SMS/Zalo thật, xác thực OTP, quên mật khẩu qua email.
- Gọi API ngân hàng, đối soát tự động, hoàn tiền, thanh toán thẻ/ví điện tử.
- Ký số, hợp đồng PDF có chữ ký điện tử, hóa đơn điện tử theo Nghị định 123.
- Nhiều chi nhánh, nhiều công ty, đa tiền tệ.
- Sửa/xóa lịch sử chăm sóc, phản hồi, sự kiện hợp đồng.
- Đổi cấu trúc báo cáo ngoài việc tách thuế.

## 9. Definition of done

1. 5 file SQL chạy sạch theo thứ tự trên SQL Server thật; `schema.md` cập nhật đầy đủ.
2. Scaffold lại EF; app build không lỗi; không viết tay vào file scaffold.
3. Toàn bộ luồng hợp đồng chạy được từ đầu đến cuối bằng **hai phiên**: nhân viên và khách.
4. Mọi trang mới có resource key tiếng Việt + tiếng Anh, tiền/ngày đúng định dạng, dark theme, responsive.
5. Không lộ SQL thô; mã lỗi mới được dịch; minh chứng không truy cập được khi không có quyền.
6. Test trên `CustomerCareDB_Test` ghi vào `test-results.md`; bug ghi `bug-report.md`; báo cáo `report.md`.
7. Không tick "Done" khi còn case FAIL/BLOCKED chưa xử lý.
