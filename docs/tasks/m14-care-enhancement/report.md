# M14 - Báo cáo bàn giao: Nâng cấp chăm sóc khách hàng

## 1. Đã làm

Toàn bộ file `database/07_CareEnhancement.sql` được triển khai thành 4 lát cắt, không cắt bớt:

1. **Vòng đời việc chăm sóc**: `Planned → Done/Cancelled`, dời lịch, hoàn tất kèm hẹn lần sau.
   Mọi thao tác đi qua `sp_AddCareTask`, `sp_CompleteCare`, `sp_RescheduleCare`, `sp_CancelCare`
   (không ghi thẳng `CARE`).
2. **Tự sinh việc, SLA, leo thang**: `sp_GenerateCareTasks`, `sp_RunCareJobs` chạy lúc khởi động và
   mỗi 24 giờ (`CareJobService`), `sp_EscalateOverdueFeedback`; nhóm chuông việc quá hạn.
3. **Khảo sát CSAT/NPS qua cổng khách**: `sp_SubmitSurvey`, `vw_PendingSurvey`,
   `/portal/surveys` (danh sách chờ + đã trả lời) và form trả lời; CSAT thấp tự sinh khiếu nại
   qua trigger.
4. **Người đầu mối, SLA phản hồi, báo cáo**: tab người đầu mối ở `/customers/{id}`, panel SLA và
   lịch sử ở `/feedbacks/{id}`, `/care/insights` (khách bị bỏ quên + điểm chăm sóc), tab
   `/reports/care-kpi` và xuất CSV.

### Giao diện M14

- `/care` có 3 tab: **Lịch** (`schedule`), **Việc của tôi** (`mine`), **Nhật ký** (`log`);
  Manager xem được cả đội bằng `?all=true`.
- `/care/{id}`: chi tiết việc với 3 form **Hoàn tất / Dời lịch / Huỷ** (huỷ hỏi lại qua
  `_ConfirmDialog`); ô điểm hài lòng chỉ hiện với loại chăm sóc bắt buộc khảo sát.
- `/care/insights`, `/care/create`; trang báo cáo thêm tab **Chỉ số chăm sóc**.

## 2. Đường dẫn chính

| Khu vực | Tệp |
|---|---|
| CSDL | `database/07_CareEnhancement.sql`; `database/init.sh`; `README.md`; `.agents/skills/ccm-database/references/schema.md` |
| Dịch vụ | `src/CcmWeb/Services/CareService.cs`, `SurveyService.cs`, `ContactPersonService.cs`, `CareJobService.cs`, `NotificationService.cs`, `FeedbackService.cs`, `ContactService.cs`, `ReportService.cs` |
| Controller | `CareController.cs`, `CustomersController.cs`, `FeedbacksController` (view), `ReportsController.cs`, `PortalController.cs` |
| Giao diện | `Views/Care/*`, `Views/Customers/_TabContacts.cshtml` + `_ContactPersonForm.cshtml`, `Views/Feedbacks/_SlaPanel.cshtml` + `_HistoryPanel.cshtml`, `Views/Reports/CareKpi.cshtml` + `_CareKpiTable.cshtml`, `Views/Portal/Surveys.cshtml`, `Survey.cshtml`, `_PortalPendingSurveys.cshtml`, `_PortalSurveyAnswers.cshtml` |
| Tài nguyên | `Resources/SharedResource.resx`, `SharedResource.en.resx` (thêm ~183 key VI/EN) |
| Tài liệu | `docs/tasks/m14-care-enhancement/requirements.md`, `plan.md`, `bug-report.md`, `test-results.md`, `report.md` |

## 3. Kết quả kiểm thử thực tế

Xem chi tiết ở `test-results.md`. Tóm tắt:

- **33/33 ca PASS**, không còn PARTIAL. Hai ca từng PARTIAL đã chạy lại bằng tài khoản nhân viên
  (`john`): T19 thấy `ChangedByEmployeeID = 1` trong `FEEDBACK_HISTORY`; T30 thấy nhóm chuông
  "Việc chăm sóc quá hạn" count 1 với item trỏ `/care/21` mở được 200.
- `dotnet build`: 0 lỗi. `dotnet test`: **222/222 PASS**.
- Chạy thật trên `CustomerCareDB_Test` (SQL) và `CustomerCareDB` (dev) với app ở `localhost:5199`.

### Lỗi phát hiện và đã sửa trong vòng test

- **B03.1**: tab KPI lỗi 500 do `DECIMAL` đọc thành `Double` → đổi record sang `decimal?`.
- **B03.2**: ô điểm hài lòng hiện với mọi loại chăm sóc, DB từ chối mã 50040 → chỉ hiện khi loại
  chăm sóc có `RequiresSurvey`.
- (B01, B02 đã sửa ở bước SQL.)

## 4. Quyết định đã chốt

- Sales chỉ đọc phần chăm sóc; tạo/hoàn tất/dời/huỷ chỉ Manager và Support (kiểm bằng quyền,
  không chỉ ẩn nút).
- Không làm màn quản trị `CARE_RULE` / `CARE_POLICY` / `SLA_POLICY` trong M14 (ngoài phạm vi).
- "Việc của tôi" là tab của `/care`, không phải trang riêng.
- Chỉ mời khảo sát từ việc loại `Survey`; việc tự sinh giao cho người phụ trách khách; không sinh
  việc có ngày quá khứ.
- Giữ `USE CustomerCareDB;` trong file 07; bản sao test đổi tên DB.
- Bổ sung ngoài file 07 gốc: `vw_PendingSurvey` (90 ngày) và grant cho `role_Sales`/`role_Support`.
- Nhãn hiển thị của `vw_CustomerHealth` đổi thành **"Điểm chăm sóc khách hàng"** (Anh: *Customer care
  score*) để không gây hiểu lầm là chỉ số y tế; tên view/cột/code vẫn giữ `Health` vì là định danh SQL.
- **Công thức điểm chăm sóc chỉnh sau phản hồi của người dùng** (điểm tự tụt dù không có gì sai):
  - "Gần đây" tính theo **lần chạm cuối** = việc `CARE` đã `Done` **hoặc** một liên lạc `Outbound`
    (nhân viên chủ động gọi). Liên lạc `Inbound` của khách không tính.
  - Mức điểm thời gian đổi **25 / 18 / 10** (trước là 25 / 12 / 0) — thời gian không làm điểm về 0.
  - "Hài lòng" lấy **câu trả lời CSAT gần nhất** (trước là trung bình 90 ngày, hết 90 ngày bị mất
    điểm); chỉ dùng 15 khi khách **chưa từng** trả lời.
  - `vw_NeglectedCustomers` dùng cùng định nghĩa "lần chạm cuối" để không mâu thuẫn với điểm; nhãn
    đổi thành "Liên lạc gần nhất" / "Số ngày từ lần liên lạc cuối".
  - Với dữ liệu dev: khách 9 ra khỏi danh sách bỏ quên (có liên lạc 26/09), khách 4/8/10 vẫn còn;
    khách 1 vẫn 46 "Cần theo dõi" vì tín hiệu xấu thật (CSAT 2, 3 phản hồi treo, hợp đồng còn 11 ngày).

## 5. Việc còn lại / cần anh quyết

- Không còn ca kiểm thử nào phải chạy lại. Việc duy nhất còn chờ: anh duyệt để commit M14.
- Dữ liệu thử đang nằm trên `CustomerCareDB` (Care 19 huỷ, Care 20 dời, Care 22 hoàn tất sinh
  Care 30, Care 31/32 tạo mới, 1 người đầu mối ở khách 1, khảo sát Care 9). Nếu muốn DB dev sạch,
  cần dựng lại 01→07.
- Chưa commit gì; nhánh vẫn còn nhiều thay đổi chưa commit từ các module trước.

**Đang chờ duyệt**: nghiệm thu M14 và quyết định commit (một commit cho module) sau khi anh xem
`test-results.md`.
