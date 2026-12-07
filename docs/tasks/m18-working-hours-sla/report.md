# M18 - Báo cáo

## 1. Đã làm

- **SQL** `database/10_WorkingHoursSla.sql`:
  - `WORKING_HOUR`: một dòng mỗi thứ (1 = Thứ Hai ... 7 = Chủ Nhật), `IsWorking`, `StartTime`,
    `EndTime`; mặc định Thứ Hai - Thứ Sáu 08:00-17:00, cuối tuần nghỉ; ràng buộc khung giờ hợp lệ.
  - `HOLIDAY`: ngày lễ Việt Nam 2026, 2027 (Tết Dương lịch, Tết Nguyên Đán, 30/04, 01/05, 02/09).
  - `dbo.fn_AddWorkingHours(@Start, @Hours)`: cộng giờ làm việc, bỏ qua ban đêm, cuối tuần, ngày lễ;
    dời thời điểm bắt đầu ngoài giờ vào khung làm việc; xác định thứ không phụ thuộc `DATEFIRST`.
  - Tạo lại `trg_Feedback_SetDueBySLA` (DueDate theo giờ làm việc, vẫn giữ hạn nhập tay) và
    `vw_FeedbackSla` (`FirstResponseDueTime`, `FirstResponseBreached` theo giờ làm việc).
  - File an toàn khi chạy lại: bảng chỉ tạo khi thiếu, ngày lễ/thứ chỉ thêm khi thiếu, hàm/trigger/view
    luôn tạo lại.
- **Quy trình CSDL**:
  - `database/init.sh`: chạy file 10 sau file 09.
  - `tests/CcmWeb.Tests/TestDatabase.cs`: dựng CSDL kiểm thử từ `01`→`10`.
  - `README.md`: cập nhật số file, lệnh chạy và mô tả `db-init`.
  - `.agents/skills/ccm-database/references/schema.md`: thêm mục "Working-hour SLA (file 10)".
- **Tài liệu**: `docs/design.md` mục 6.11 ghi hạn xử lý tính theo giờ làm việc; thêm
  `requirements.md`, `plan.md`, `test-results.md`, `bug-report.md`, báo cáo này.
- **Không đổi mã ứng dụng**: `FeedbackService` vẫn đọc `vw_FeedbackSla`; KPI/báo cáo vẫn đọc
  `DueDate` nên tự động theo quy tắc mới.

## 2. Kiểm chứng đã chạy

| Lệnh / thao tác | Kết quả |
|---|---|
| `dotnet build src\CcmWeb\CcmWeb.csproj` | 0 lỗi |
| `dotnet test tests\CcmWeb.Tests\CcmWeb.Tests.csproj` | 254/254 PASS |
| File 10 chạy 2 lần trên `CustomerCareDB` | PASS, không nhân đôi dữ liệu |
| `fn_AddWorkingHours` với 6 mốc giờ | PASS |
| `/feedbacks` và `/feedbacks/5` sau khi áp file 10 | PASS (200, view đọc bình thường) |

## 3. Chưa chạy / cần làm tiếp

- Chưa dựng lại Docker để xác nhận `db-init` chạy file 10 trên container.
- Chưa hỗ trợ nhiều ca trong ngày hoặc ca qua nửa đêm (ngoài phạm vi).

## 4. Bước chờ duyệt

- Người dùng xem lại M18 và đồng ý commit/push. Đây là hạng mục cuối trong nhóm "làm 2 cái đầu
  trước"; các việc còn để sau: in PDF (cần thư viện, phải xin phép) và email/SMS (ngoài phạm vi).
