# M15 - Kế hoạch triển khai

Làm theo thứ tự SQL → Service → Controller → View, mỗi bước build được. Không sửa ngoài phạm vi
`requirements.md`.

## Bước 1 - SQL `database/08_CareOperations.sql`

File chạy lại an toàn, UTF-8 no-BOM, LF, theo mẫu file 06/07.

1. `CUSTOMER_HEALTH_SNAPSHOT`: bảng + PK + FK `CUSTOMER`, UQ `(CustomerID, SnapshotDate)`, CHECK
   điểm 0–100 và trạng thái `Good/Watch/AtRisk`.
2. `CONTRACT_FILE`: bảng + PK + FK `CONTRACT` (cascade), FK `EMPLOYEE` (người tải), CHECK kích thước
   1..10 MB.
3. `CREATE OR ALTER VIEW vw_CareAlerts`: giữ nguyên 3 loại cũ, thêm `CareUpcoming` cho
   `ScheduledDate BETWEEN today+1 AND today+3`.
4. `CREATE OR ALTER VIEW vw_CustomerHealthTrend`: điểm hiện tại + lần chụp gần nhất trước hôm nay +
   `ScoreChange` (NULL nếu chưa có).
5. `CREATE OR ALTER PROCEDURE sp_SnapshotCustomerHealth @SnapshotDate = NULL`: xoá và ghi lại đúng
   ngày; trả số dòng.
6. `CREATE OR ALTER PROCEDURE sp_RunCareJobs`: thêm `EXEC sp_SnapshotCustomerHealth`.
7. Grant: Manager đã đủ qua schema; Sales/Support `SELECT` view mới, `SELECT`/`INSERT`/`DELETE`
   `CONTRACT_FILE` (Sales), `SELECT` (Support). Ghi chú không cấp cho khách (khách đi qua app).
8. Cập nhật `database/init.sh`, `docker-compose.yml` (nếu cần volume), `README.md` và
   `.agents/skills/ccm-database/references/schema.md`.

## Bước 2 - Entity và DbContext

- Thêm `Models/Entities/CustomerHealthSnapshot.cs`, `ContractFile.cs`, `VwCustomerHealthTrend.cs`
  theo đúng kiểu scaffold.
- `ApplicationDbContext.cs` (file scaffold): thêm `DbSet` mới. Nếu không tiện sửa file scaffold, thêm
  bằng partial trong `ApplicationDbContext.Custom.cs` (không dùng `[NotMapped]`).
- Không cần `UseSqlOutputClause(false)` cho hai bảng mới vì không có trigger.

## Bước 3 - Quản trị quy tắc chăm sóc

- `Models/ViewModels/CareConfigViewModels.cs`: `CareConfigViewModel` gồm 3 danh sách, form quy tắc,
  dòng hạn mức, dòng SLA; validation mirror CHECK.
- `Services/ICareConfigService.cs` + `CareConfigService.cs`: đọc/ghi 3 bảng, `RunJobsAsync()` gọi
  `sp_RunCareJobs`, dịch lỗi SQL.
- `Controllers/AdminCareRulesController.cs`: `GET /admin/care-rules`; `POST /create`, `/{id}/update`,
  `/{id}/toggle`, `/policies`, `/sla`, `/run` - đều `[Authorize(Roles = Manager)]`.
- Views: `Views/Admin/CareRules.cshtml` (header + partial), `_CareRuleTable`, `_CareRuleDialog`,
  `_CarePolicyTable`, `_SlaPolicyTable`. Thêm tab vào `_AdminTabs.cshtml`.

## Bước 4 - Nhắc trước hạn + lịch sử điểm

- `Helpers/WorkConstants.cs`: `CareAlertType.CareUpcoming`; hằng số số ngày nhắc (3), số ngày job.
- `INotificationService`/`NotificationService`: nhóm `GetMyCareUpcomingAsync`, chỉ thêm khi có
  `employeeId`.
- `Models/ViewModels/CareViewModels.cs`: thêm `ScoreChange`, `SnapshotDate` vào dòng điểm; thêm
  `HealthTrendErrorKey` nếu cần.
- `ICareService`/`CareService`: đọc `vw_CustomerHealthTrend` thay cho `vw_CustomerHealth` ở insights
  (hoặc bổ sung dictionary xu hướng); giữ `vw_CustomerHealth` cho nơi khác.
- `Views/Care/Insights.cshtml`: thêm cột xu hướng; tách phần bảng điểm sang `_HealthTable.cshtml` để
  trang không dài thêm.
- `CareJobService` không đổi (vẫn gọi `sp_RunCareJobs`, giờ đã chụp snapshot).

## Bước 5 - Tệp đính kèm hợp đồng

- `Models/ViewModels/ContractFileViewModels.cs`: `ContractFileRow` (không chứa dữ liệu nhị phân) và
  `ContractFileUploadViewModel` (IFormFile + validation).
- `Services/IContractFileService.cs` + `ContractFileService.cs`: `ListAsync(contractId)`,
  `GetAsync(contractId, fileId, customerId?)`, `UploadAsync`, `DeleteAsync`; giới hạn đuôi/kích thước,
  kiểm quyền sở hữu khi có `customerId`.
- `ContractsController`: `POST /contracts/{id}/files`, `GET /contracts/{id}/files/{fileId}`,
  `POST /contracts/{id}/files/{fileId}/delete`; đọc tệp trả `File(...)`.
- `PortalController`: `GET /portal/contracts/{id}/files/{fileId}` kiểm khách sở hữu hợp đồng.
- Views: `Views/Contracts/_DetailFiles.cshtml` (partial trên `Details.cshtml`),
  `Views/Portal/_PortalContractFiles.cshtml` (partial trên `Portal/Contract.cshtml`). Dùng
  `_ConfirmDialog` cho xoá.
- `Program.cs`: đăng ký service mới.

## Bước 6 - Resource VI/EN

Thêm key cho: tab admin, ba khối cấu hình, nút áp dụng, thông báo thành công/lỗi, nhóm chuông, cột xu
hướng, khối tệp (tiêu đề, nút, giới hạn, lỗi, xác nhận xoá, rỗng). Cả `SharedResource.resx` và
`SharedResource.en.resx`, UTF-8 no-BOM, cùng bộ key.

## Bước 7 - Test

Dựng lại `CustomerCareDB_Test` 01→08, áp 08 lên `CustomerCareDB`.
Chạy `dotnet build`, `dotnet test`; kiểm bằng trình duyệt với `john`, `mary`, `david`, `abc`.

### Ca kiểm thử dự kiến

| ID | Nội dung | Kỳ vọng |
|---|---|---|
| T01 | Chạy 08 hai lần | Không lỗi, bảng/view/proc tồn tại, dữ liệu cũ giữ nguyên |
| T02 | `sp_SnapshotCustomerHealth` hai lần cùng ngày | Mỗi khách đúng 1 dòng/ngày, số dòng = số khách active |
| T03 | Job hằng ngày | Sau `sp_RunCareJobs`, snapshot có ngày hôm nay |
| T04 | `vw_CareAlerts` | Có `CareUpcoming` cho việc mai→3 ngày, không gồm hôm nay/quá hạn |
| T05 | `vw_CustomerHealthTrend` | `ScoreChange` = điểm hiện tại − lần chụp trước hôm nay; chưa có → NULL |
| T06 | Manager mở `/admin/care-rules` | 3 khối, dữ liệu đúng 8 quy tắc/4 hạng/3 SLA |
| T07 | Tạo/sửa/khoá quy tắc hợp lệ | CSDL đổi, toast thành công |
| T08 | Quy tắc sai (Birthday lệch −10, loại chăm sóc khoá) | Bị chặn, thông báo đúng field |
| T09 | Sửa hạn mức hạng và SLA sai | 7–730 và `Resolve ≥ First > 0` được giữ |
| T10 | "Áp dụng ngay" | Gọi job, có việc/snapshot mới, toast |
| T11 | Sales/Support mở `/admin/care-rules` | 403/redirect đúng |
| T12 | Chuông nhân viên có việc 1–3 ngày tới | Nhóm "sắp tới" hiện đúng số, mở đúng việc |
| T13 | Không có việc sắp tới | Nhóm ẩn |
| T14 | `/care/insights` | Cột xu hướng đúng tăng/giảm/ngang/NULL |
| T15 | Tải tệp hợp đồng (Manager/Sales) | Lưu, hiện tên/kích thước/người tải |
| T16 | Tải tệp sai đuôi/quá 10 MB | Bị chặn, thông báo, dữ liệu không đổi |
| T17 | Tải xuống tệp | Đúng nội dung, attachment, nosniff |
| T18 | Xoá tệp có xác nhận | Mất dòng, tải lại 404 |
| T19 | Support tải lên/xoá | 403, nhưng tải xuống được |
| T20 | Khách xem/tải tệp hợp đồng của mình | 200 đúng nội dung |
| T21 | Khách mở tệp hợp đồng khách khác | 404 |
| T22 | `dotnet build` / `dotnet test` | 0 lỗi, toàn bộ PASS |
| T23 | Hồi quy M14 | 33/33 ca cũ vẫn đúng (test tay các ca chính: chuông quá hạn, phiếu khảo sát, insights) |

## Bước 8 - Báo cáo

`report.md` + `test-results.md` trong cùng thư mục; chờ người dùng duyệt commit (toàn bộ M14, các sửa
UI và M15 đang chưa commit).
