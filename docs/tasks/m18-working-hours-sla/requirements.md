# M18 - SLA theo giờ làm việc

## 1. Mục tiêu

Hiện nay hạn xử lý phản hồi (`FEEDBACK.DueDate`) và hạn phản hồi đầu tiên được tính bằng cách cộng
giờ đồng hồ vào `CreatedTime`. Vì vậy một phản hồi tạo lúc 16:00 thứ Sáu, hạn 24 giờ, bị tính là quá
hạn vào 16:00 thứ Bảy - ngoài giờ làm việc, trong khi nhân viên chỉ làm 08:00-17:00 các ngày làm việc.

M18 tính SLA theo **giờ làm việc**: chỉ cộng giờ trong khung làm việc của ngày làm việc, bỏ qua
thứ Bảy, Chủ nhật và ngày lễ. Mục tiêu là hạn xử lý phản ánh đúng thời gian nhân viên thực sự có.

Ngoài phạm vi: nhiều ca làm việc trong một ngày, múi giờ, lịch làm việc theo từng nhân viên, màn hình
quản trị giờ làm việc (giống `SLA_POLICY`, Manager sửa bằng SQL), thay đổi cách tính của chat/inbox
(M12 giữ nguyên).

## 2. Hiện trạng liên quan

- `database/07_CareEnhancement.sql`:
  - `SLA_POLICY(Priority, FirstResponseHours, ResolveHours)` với (1) 4/24, (2) 8/72, (3) 24/168.
  - `trg_Feedback_SetDueBySLA` đặt `DueDate = CAST(DATEADD(HOUR, ResolveHours, CreatedTime) AS DATE)`.
  - `vw_FeedbackSla` tính `FirstResponseDueTime = DATEADD(HOUR, FirstResponseHours, CreatedTime)` và
    `IsOverdue` theo `DueDate`.
- `FeedbackService` chỉ đọc `vw_FeedbackSla` (`DueDate`, `HoursUntilDue`, `FirstResponseDueTime`,
  `FirstResponseBreached`); không tự tính lại SLA.
- Đã có tiền lệ: `CARE_POLICY`, `CARE_RULE`, `SLA_POLICY` không có màn hình quản trị, Manager sửa
  bằng SQL.

## 3. Yêu cầu chức năng

### 3.1. Lịch làm việc

- Bảng `WORKING_HOUR` một dòng cho mỗi thứ (1 = Thứ Hai ... 7 = Chủ Nhật):
  `DayOfWeek`, `IsWorking`, `StartTime`, `EndTime`. Ngày không làm việc để giờ NULL.
- Dữ liệu mặc định: Thứ Hai - Thứ Sáu 08:00-17:00; Thứ Bảy, Chủ Nhật nghỉ.
- Bảng `HOLIDAY(HolidayDate, HolidayName)`. Dữ liệu mặc định: các ngày lễ Việt Nam 2026 (Tết Dương
  lịch, Tết Nguyên Đán, 30/04, 01/05, 02/09) và các ngày lễ đã biết của 2027.
- File `database/10_WorkingHoursSla.sql` chạy sau file 09, an toàn khi chạy lại (chỉ thêm bảng/ngày
  lễ còn thiếu, luôn tạo lại hàm/trigger/view).

### 3.2. Hàm cộng giờ làm việc

`dbo.fn_AddWorkingHours(@Start DATETIME2, @Hours INT) RETURNS DATETIME2`:

- `@Hours <= 0` trả lại `@Start`.
- Bắt đầu ngoài giờ (trước 08:00, sau 17:00, ngày nghỉ, ngày lễ) thì dời tới thời điểm làm việc kế
  tiếp.
- Cộng dần theo phút, hết khung giờ của ngày thì sang ngày làm việc kế tiếp; bỏ qua thứ Bảy, Chủ
  nhật và `HOLIDAY`.
- Có chốt an toàn để không lặp vô hạn nếu bảng giờ làm việc bị xoá trống.

### 3.3. Áp dụng vào SLA

- `trg_Feedback_SetDueBySLA`: `DueDate = CAST(dbo.fn_AddWorkingHours(CreatedTime, ResolveHours) AS DATE)`
  khi `DueDate` đang NULL (giữ nguyên quy tắc "hạn nhập tay được giữ").
- `vw_FeedbackSla`:
  - `FirstResponseDueTime = dbo.fn_AddWorkingHours(CreatedTime, FirstResponseHours)`.
  - `FirstResponseBreached` so `FirstResponseTime` với hạn mới.
  - `IsOverdue`, `HoursUntilDue` giữ cách tính theo `DueDate` như trước (không đổi hình dạng view).
- Không đổi `SLA_POLICY`, không đổi thủ tục KPI/báo cáo: chúng đọc `DueDate` nên hưởng lợi tự động.

### 3.4. Tài liệu và triển khai

- Thêm file 10 vào `database/init.sh`, `tests/CcmWeb.Tests/TestDatabase.cs`, `README.md`.
- Cập nhật `.agents/skills/ccm-database/references/schema.md` (bảng mới, hàm mới, câu lệnh chạy).
- Ghi chú trong `docs/design.md` mục phản hồi: hạn xử lý tính theo giờ làm việc.

## 4. Ràng buộc kỹ thuật

- CSDL giữ nghiệp vụ: ứng dụng không tự tính SLA, chỉ đọc view.
- Không thêm thư viện, không thêm màn hình.
- Trigger vẫn không ghi cột do trigger khác sở hữu và vẫn giữ điều kiện `DueDate IS NULL`.
- Test trên SQL Server thật; mỗi test dùng ngày cố định, không phụ thuộc ngày chạy.

## 5. Tiêu chí hoàn thành

1. Thứ Hai 09:00 + 4 giờ = Thứ Hai 13:00.
2. Thứ Hai 16:00 + 4 giờ = Thứ Ba 11:00.
3. Thứ Sáu 16:00 + 4 giờ = Thứ Hai 11:00 (bỏ thứ Bảy, Chủ nhật).
4. Thứ Ba 01/09/2026 16:00 + 4 giờ = Thứ Năm 03/09/2026 11:00 (02/09 là ngày lễ).
5. Bắt đầu 07:00 hoặc 18:00 được dời vào khung làm việc đúng.
6. Phản hồi tạo 16:00 thứ Sáu, ưu tiên 1 (24 giờ) có `DueDate` là thứ Tư tuần sau; hạn phản hồi đầu
   tiên là 11:00 thứ Hai.
7. `dotnet build` 0 lỗi; `dotnet test` xanh; file 10 chạy lại được nhiều lần.
