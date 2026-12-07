# M18 - Kế hoạch triển khai

## Bước 1 - SQL

Tạo `database/10_WorkingHoursSla.sql`:

1. `WORKING_HOUR` (DayOfWeek 1-7 khoá chính, IsWorking, StartTime, EndTime NULL khi nghỉ, CHECK khung
   giờ hợp lệ) + dữ liệu mặc định Thứ Hai - Thứ Sáu 08:00-17:00.
2. `HOLIDAY` (HolidayDate khoá chính, HolidayName) + ngày lễ 2026, 2027.
3. `dbo.fn_AddWorkingHours(@Start DATETIME2(0), @Hours INT)`:
   - trả `@Start` khi giờ <= 0;
   - lặp theo ngày, xác định thứ bằng `DATEDIFF(DAY, '19000101', @day) % 7` (không phụ thuộc
     `DATEFIRST`);
   - bỏ ngày nghỉ/ngày lễ, dời vào `StartTime`, cộng theo phút, hết `EndTime` thì sang ngày kế;
   - chốt an toàn 10.000 vòng.
4. Tạo lại `trg_Feedback_SetDueBySLA` dùng hàm cho `DueDate`.
5. Tạo lại `vw_FeedbackSla` dùng hàm cho `FirstResponseDueTime`/`FirstResponseBreached`.

File 07 giữ nguyên; file 10 phải chạy sau cùng.

## Bước 2 - Đưa file 10 vào quy trình

- `database/init.sh`: một dòng `run -i /database/10_WorkingHoursSla.sql` sau file 09.
- `tests/CcmWeb.Tests/TestDatabase.cs`: thêm `10_WorkingHoursSla.sql` vào danh sách dựng CSDL.
- `README.md`: cập nhật số file và lệnh chạy `01`→`10`.
- `.agents/skills/ccm-database/references/schema.md`: thêm hai bảng, hàm, ghi chú giờ làm việc.
- `docs/design.md` mục phản hồi: một dòng về hạn tính theo giờ làm việc.

## Bước 3 - Test

`tests/CcmWeb.Tests/WorkingHoursSlaTests.cs` trên SQL Server thật:

| Test | Kỳ vọng |
|---|---|
| Trong một ngày | Thứ Hai 09:00 + 4 = 13:00 |
| Qua cuối ngày | Thứ Hai 16:00 + 4 = Thứ Ba 11:00 |
| Qua cuối tuần | Thứ Sáu 16:00 + 4 = Thứ Hai 11:00 |
| Qua ngày lễ | Thứ Ba 01/09/2026 16:00 + 4 = Thứ Năm 03/09/2026 11:00 |
| Trước giờ làm | Thứ Hai 07:00 + 1 = 09:00 |
| Sau giờ làm | Thứ Hai 18:00 + 1 = Thứ Ba 09:00 |
| 0 giờ | trả lại đúng thời điểm bắt đầu |
| Trigger | Feedback tạo 16:00 thứ Sáu, ưu tiên 1: `DueDate` = thứ Tư tuần sau |
| View | `FirstResponseDueTime` = 11:00 thứ Hai |

Test trigger thêm một phản hồi rồi xoá trong `finally`; không đụng dữ liệu mẫu khác.

## Bước 4 - Chạy

1. Áp file 10 vào CSDL phát triển `CustomerCareDB`.
2. `dotnet build`, `dotnet test`.
3. Ghi `test-results.md`, `bug-report.md`, `report.md`; commit + push nếu người dùng đồng ý.
