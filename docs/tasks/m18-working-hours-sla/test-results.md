# M18 - Kết quả kiểm thử

Ngày chạy: 07/12/2026. Môi trường: SQL Server `localhost\SQLEXPRESS`, CSDL kiểm thử
`CustomerCareDB_Test` dựng lại từ `database/01`→`10`; CSDL phát triển `CustomerCareDB` đã áp file 10.

## 1. Tổng quát

| Lệnh | Kết quả |
|---|---|
| `dotnet build src\CcmWeb\CcmWeb.csproj` | 0 lỗi, 1 cảnh báo có sẵn ở `CustomerService.cs(226)` (M14) |
| `dotnet test tests\CcmWeb.Tests\CcmWeb.Tests.csproj` | **254/254 PASS** (trước M18: 246; thêm 8 test) |
| `sqlcmd ... -i database\10_WorkingHoursSla.sql` lần 1 | PASS |
| `sqlcmd ... -i database\10_WorkingHoursSla.sql` lần 2 | PASS (an toàn khi chạy lại, không nhân đôi ngày lễ) |

### Test mới - `tests/CcmWeb.Tests/WorkingHoursSlaTests.cs`

| Test | Kỳ vọng | Kết quả |
|---|---|---|
| Trong một ngày | Thứ Hai 09:00 + 4 = 13:00 | PASS |
| Qua cuối ngày | Thứ Hai 16:00 + 4 = Thứ Ba 11:00 | PASS |
| Qua cuối tuần | Thứ Sáu 16:00 + 4 = Thứ Hai 11:00 | PASS |
| Qua ngày lễ | Thứ Ba 01/09/2026 16:00 + 4 = Thứ Năm 03/09/2026 11:00 | PASS |
| Trước giờ làm | Thứ Hai 07:00 + 1 = 09:00 | PASS |
| Sau giờ làm | Thứ Hai 18:00 + 1 = Thứ Ba 09:00 | PASS |
| 0 giờ | trả lại đúng thời điểm bắt đầu | PASS |
| Trigger + view | Feedback 16:00 thứ Sáu, ưu tiên 1: `DueDate` = 09/12/2026, `FirstResponseDueTime` = 07/12/2026 11:00 | PASS |

Test trigger thêm một phản hồi rồi xoá trong `finally`; dữ liệu mẫu khác không đổi.

## 2. Kiểm tra tay

| # | Thao tác | Kỳ vọng | Kết quả |
|---|---|---|---|
| 1 | `fn_AddWorkingHours` với 6 mốc giờ trên CSDL phát triển | Kết quả giống bảng test | PASS |
| 2 | Chạy lại file 10 trên CSDL đã có dữ liệu | Không lỗi, không nhân đôi `HOLIDAY`/`WORKING_HOUR` | PASS |
| 3 | Mở `/feedbacks` (john) | Trang đọc `vw_FeedbackSla` bình thường, không lỗi 500 | PASS |
| 4 | Mở `/feedbacks/5` | Trang chi tiết tải được, có phần hạn xử lý | PASS |

## 3. Ghi chú

- Chỉ phản hồi **tạo mới sau khi áp file 10** nhận hạn theo giờ làm việc. Các phản hồi cũ giữ
  `DueDate` đã có, vì không phân biệt được hạn nhập tay với hạn do trigger cũ điền. Điều này đã ghi
  trong đầu file 10 và `schema.md`.
- Ứng dụng không phải sửa mã: `FeedbackService` vẫn đọc `vw_FeedbackSla` với đúng các cột cũ.

## 4. Chưa chạy

- Chưa thử trên Docker (`init.sh` mới thêm dòng file 10, chưa dựng lại container).
- Chưa kiểm với một bảng giờ làm việc nhiều ca hoặc có ca qua nửa đêm (ngoài phạm vi M18).
