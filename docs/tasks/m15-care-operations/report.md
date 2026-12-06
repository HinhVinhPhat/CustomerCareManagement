# M15 - Báo cáo bàn giao

Ngày: 06/12/2026. Trạng thái: **đã triển khai và kiểm thử xong phần làm được; chờ duyệt trước khi
commit**. Chưa có thay đổi nào được commit trong phiên này (M14, các sửa giao diện trước đó và M15 đều
còn trong working tree).

## 1. Đã làm

### 1.1. CSDL - `database/08_CareOperations.sql`

- `CUSTOMER_HEALTH_SNAPSHOT`: điểm + 4 thành phần theo ngày, UQ `(CustomerID, SnapshotDate)`.
- `CONTRACT_FILE`: tệp đính kèm lưu `VARBINARY(MAX)`, FK `CONTRACT` (cascade), FK `EMPLOYEE`, CHECK
  1..10 MB.
- `vw_CareAlerts`: thêm `CareUpcoming` (việc `Planned` từ mai đến +3 ngày), giữ nguyên 3 loại cũ.
- `vw_CustomerHealthTrend`: điểm hiện tại, điểm lần chụp gần nhất **trước hôm nay**, `ScoreChange`
  (NULL khi chưa có), `PreviousSnapshotDate`.
- `sp_SnapshotCustomerHealth @SnapshotDate`: xoá-và-ghi trong ngày, chạy lại vẫn 1 bộ dòng/ngày.
- `sp_RunCareJobs`: gọi thêm `sp_SnapshotCustomerHealth` để job hằng ngày và nút "Áp dụng ngay" đều có
  lịch sử.
- Grants cho Sales/Support; cập nhật `database/init.sh`, `README.md`, `schema.md`.

### 1.2. Quản trị quy tắc - `/admin/care-rules` (chỉ Manager)

- `CareConfigService` + `AdminCareRulesController`: đọc/ghi `CARE_RULE`, `CARE_POLICY`, `SLA_POLICY`;
  thêm/sửa/khoá-mở quy tắc; lưu hạn mức 4 hạng và SLA 3 mức; "Áp dụng ngay" gọi `sp_RunCareJobs`.
- Validation bám CHECK: 5 sự kiện, dấu lệch ngày theo sự kiện, 4 hạng, loại chăm sóc đang hoạt động,
  7–730 ngày, `ResolveHours ≥ FirstResponseHours > 0`.
- View: `CareRules.cshtml` + 4 partial (`_CareRuleTable`, `_CareRuleDialog`, `_CarePolicyTable`,
  `_SlaPolicyTable`), tab mới trong `_AdminTabs.cshtml`.

### 1.3. Nhắc trước hạn + lịch sử điểm

- `CareAlertType.CareUpcoming`, nhóm chuông "Việc chăm sóc sắp tới" (`NotificationService`,
  `NotificationSummaryViewModel`), mở `/care/{id}`.
- `CareService` đọc `vw_CustomerHealthTrend`; cột "So với lần chụp trước" trong `Care/Insights.cshtml`
  hiện `+n`/`-n`/`0`/`Chưa có dữ liệu`.

### 1.4. Tệp đính kèm hợp đồng

- `ContractFileService`: `ListAsync`, `GetAsync(contractId, fileId, customerId?)`, `UploadAsync`,
  `DeleteAsync`; giới hạn 10 MB và 6 đuôi; kiểm sở hữu khi có `customerId`.
- `ContractsController`: `POST /contracts/{id}/files`, `GET /contracts/{id}/files/{fileId}` (attachment
  + `nosniff`), `POST /contracts/{id}/files/{fileId}/delete`.
- `PortalController`: `GET /portal/contracts/{id}/files/{fileId}` kiểm hợp đồng thuộc khách đang đăng
  nhập (sai → 404).
- Partial `Views/Contracts/_DetailFiles.cshtml` (gắn `Details.cshtml`), `Views/Portal/_PortalContractFiles.cshtml`
  (gắn `Portal/Contract.cshtml`); `Utils.FormatFileSize`.

### 1.5. Khác

- Resource VI/EN: +83 key cho cả hai file, tổng 1.320 key mỗi file.
- `TestDatabase` dựng test DB 01→03, 05→08 (file 01 chạy trên `master`).
- Mapping Fluent cho 3 đối tượng M15 trong `ApplicationDbContext.Custom.cs`.
- Đăng ký DI `ICareConfigService`, `IContractFileService` trong `Program.cs`.

## 2. Kiểm thử đã chạy thật

- `dotnet build`: **0 lỗi**, 1 warning cũ (`CS8604` trong `CustomerService`).
- `dotnet test`: **222/222 PASS** trên `CustomerCareDB_Test` dựng lại từ script thật (chạy lại sau khi
  sửa hai lỗi).
- Kiểm tay trên `http://localhost:5199` (SQL Server thật): T01–T23 trong `test-results.md`, gồm
  8 quy tắc/4 hạng/3 SLA; tạo quy tắc + lưu hạn mức/SLA; chặn lệch ngày (dialog mở lại, lỗi cạnh ô);
  "Áp dụng ngay"; chặn Support; chuông sắp tới (ẩn khi rỗng); xu hướng `+2`; upload/download/delete tệp;
  chặn `.exe`; 404 sau khi xoá; khách tải tệp hợp đồng của mình (200) và hợp đồng người khác (404);
  giao diện EN/VI.
- Kết quả chi tiết: `test-results.md` (23/23 PASS). Lỗi đã sửa: `bug-report.md`.

## 3. Chưa đạt / chưa chạy

- Hai lỗi T08/T13 phát hiện trong vòng kiểm thử đã được duyệt, sửa và chạy lại: **PASS** (chi tiết
  `bug-report.md`). Không còn lỗi mở.
- Chưa thử tệp >10 MB thật (chỉ dựa vào hằng số service + CHECK).
- Không làm (ngoài phạm vi, theo thống nhất): SLA theo giờ làm việc, email/SMS, PDF hợp đồng, tìm kiếm
  toàn cục, thao tác hàng loạt/import, khuyến mãi.

## 4. Ghi chú kỹ thuật

- Hai `.resx` bị ghi sai bảng mã trong lúc thêm key, đã phục hồi từ `.resources` biên dịch: đủ 1.320
  key, tiếng Việt đúng, VI/EN song song, `LocalizationTests` PASS. Hệ quả: mất comment phân mục và thứ
  tự key đổi sang alphabet (nội dung không đổi).
- `CONTRACT_FILE`/`CUSTOMER_HEALTH_SNAPSHOT` không có trigger nên EF giữ `OUTPUT`; không đụng
  `UseSqlOutputClause` của các bảng đã có trigger.
- Dev `CustomerCareDB` đã sạch dữ liệu test: 0 tệp, 0 quy tắc `ZZ%`, snapshot chỉ còn hôm nay
  (10 dòng), hạn mức 30/60/90/180, SLA 4/24, 8/48, 24/72.

## 5. Chờ duyệt

1. Duyệt commit: toàn bộ M14 + các sửa giao diện trước đó + M15 đang nằm trong working tree (235 mục
   thay đổi). Đề xuất tách thành các commit theo mảng: M14, sửa UI, M15 SQL, M15 ứng dụng, tài liệu.
