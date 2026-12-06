# M14 - Báo cáo lỗi

Ghi theo quy trình `ccm-workflow`: triệu chứng → nguyên nhân (có bằng chứng) → cách sửa → phạm vi ảnh hưởng.
Lỗi phát hiện **trong lúc triển khai** (trước vòng kiểm thử chính thức) được sửa ngay trong phạm vi bước
đang làm; lỗi phát hiện trong vòng kiểm thử sẽ chờ anh duyệt cả lô.

## B01 - `trg_Feedback_History` lỗi 217 (vượt 32 mức lồng) khi cập nhật phản hồi

- **Trạng thái**: đã sửa trong `database/07_CareEnhancement.sql` (Bước 1), chưa kiểm thử lại toàn bộ.
- **Triệu chứng**: chạy `EXEC dbo.sp_RunCareJobs` (hoặc chỉ `UPDATE FEEDBACK SET EscalationLevel = 2
  WHERE FeedbackID = 2`) thì nhận:
  `Msg 217 ... Procedure trg_Feedback_History, Line 22 - Maximum stored procedure, function, trigger,
  or view nesting level exceeded (limit 32).`
- **Bằng chứng**: tái hiện được trên `CustomerCareDB_Test`; tắt `trg_Feedback_History` thì câu lệnh
  chạy bình thường. Gắn bản trigger ghi log tạm cho thấy một câu `UPDATE` **một dòng** sinh ra hai lần
  gọi trigger: `nest=1 del=1` (đúng) và `nest=2 del=0 ins=0` (không có dòng nào).
- **Nguyên nhân**: trigger AFTER của SQL Server **vẫn chạy khi câu lệnh không ảnh hưởng dòng nào**.
  `trg_Feedback_FillResolvedDate` (file 02) chạy `UPDATE FEEDBACK` khớp 0 dòng, việc này gọi lại
  `trg_Feedback_History` với `inserted`/`deleted` rỗng. Guard cũ chỉ kiểm tra
  `EXISTS (SELECT 1 FROM deleted)` nên với tập rỗng nó **không** return, trigger lại chạy
  `UPDATE FEEDBACK SET FirstResponseTime = ...` (0 dòng) → gọi lại chính nó → lặp đến mức 32.
- **Cách sửa**: thêm dòng đầu tiên trong thân trigger:
  `IF NOT EXISTS (SELECT 1 FROM inserted) RETURN;`
  (một câu lệnh không đổi dòng nào thì không có gì để ghi lịch sử, cũng không được cập nhật
  `FirstResponseTime`).
- **Phạm vi ảnh hưởng**: chỉ `trg_Feedback_History`. Các trigger khác của file 07 không tự ghi vào bảng
  mà chúng canh (trừ `trg_Customer_CancelCareOnDeactivate` ghi `CARE`, nhưng đó là bảng khác), nên
  không có vòng lặp tương tự. Đã chạy lại: `sp_EscalateOverdueFeedback` nâng đúng cấp 1/2,
  `sp_RunCareJobs` chạy 2 lần không sinh thêm việc.
- **Kiểm thử lại**: sẽ phủ bằng T17 (leo thang) và T10 (job chạy 2 lần) trong vòng kiểm thử M14.

## B02 - `vw_PendingSurvey` chưa có trong file 07 gốc

- **Trạng thái**: đã bổ sung (Bước 1).
- **Triệu chứng**: portal cần danh sách "khảo sát nào đang chờ tôi" nhưng file 07 chỉ có
  `vw_SatisfactionScores` (đã trả lời) và `vw_CareSchedule` (việc đang mở), không có view nào trả lời
  câu đó; nếu app tự ghép `CARE` + `CARE_TYPE` + `NOT EXISTS CUSTOMER_SURVEY` thì nghiệp vụ bị lặp ở app.
- **Cách sửa**: thêm view chỉ đọc `vw_PendingSurvey` (việc `Done` loại có `RequiresSurvey`, chưa có
  khảo sát, trong 90 ngày gần nhất) + grant cho `role_Sales`/`role_Support`.
- **Phạm vi ảnh hưởng**: chỉ thêm, không đổi object cũ. Giới hạn 90 ngày để lần chạy đầu không mời
  khảo sát cho toàn bộ dữ liệu lịch sử.


## B03 - Hai lỗi phát hiện trong vòng kiểm thử M14

### B03.1 - `/reports/care-kpi` lỗi 500: `Decimal` đọc thành `Double`

- **Trạng thái**: đã sửa; cần chạy lại T20.
- **Triệu chứng**: mở `/reports/care-kpi` năm 2026 trả về 500; log ghi
  `System.InvalidCastException: Unable to cast object of type 'System.Decimal' to type 'System.Double'`
  tại `ReportService.GetCareKpiAsync`.
- **Nguyên nhân**: `sp_CareKpiReport` trả các cột tỷ lệ/điểm bằng `DECIMAL(5,1)` và `AVG(...)` kiểu `DECIMAL`,
  nhưng record `CareKpiRow`/`CareDashboardRow` khai báo `double?`. `SqlQueryRaw` ánh xạ theo kiểu khai báo nên
  `SqlDataReader.GetDouble` gặp `Decimal` và ném lỗi.
- **Cách sửa**: đổi các thuộc tính đó sang `decimal?`, bỏ các ép kiểu `(decimal)` thừa ở phần xuất CSV và view
  `_CareKpiTable`.
- **Phạm vi ảnh hưởng**: chỉ tab KPI và file CSV của nó; các báo cáo cũ không đổi.

### B03.2 - Ô điểm hài lòng hiện với mọi loại chăm sóc

- **Trạng thái**: đã sửa; cần chạy lại T12.
- **Triệu chứng**: hoàn tất việc loại `AfterSales` kèm điểm 5 bị từ chối với thông báo
  "A satisfaction score is only allowed for a care type that requires a survey." (mã 50040) và việc vẫn `Planned`.
- **Nguyên nhân**: `Task.cshtml` luôn vẽ ô chọn điểm, trong khi `sp_CompleteCare` chỉ nhận điểm cho loại có
  `CARE_TYPE.RequiresSurvey = 1`.
- **Cách sửa**: thêm `CareTaskDetailsViewModel.RequiresSurvey` (controller tra `CareTypeOption` đang hoạt động) và
  chỉ vẽ ô điểm khi giá trị này đúng. Server vẫn kiểm tra lại bằng chính thủ tục, nên yêu cầu POST tự tạo vẫn bị chặn.
- **Phạm vi ảnh hưởng**: chỉ trang chi tiết việc; không đổi dữ liệu.
