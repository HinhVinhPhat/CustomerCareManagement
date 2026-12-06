# M14 - Kế hoạch triển khai

Theo `requirements.md`. Thứ tự: **SQL → scaffold → Hằng số/Dịch lỗi → Service → Controller → View/JS →
Resource → Kiểm thử**. Mỗi bước xong mới sang bước sau; không sửa mã nguồn trong lúc chạy vòng kiểm thử.

Ước lượng: **8–12 ngày làm việc** (SQL + app + test). Chia 4 lát cắt để có thể dừng giữa đường mà hệ
thống vẫn chạy được, nhưng **chỉ chạy vòng kiểm thử một lần ở cuối** (trừ khi anh muốn test từng lát).

---

## Bước 0 - Chuẩn bị

- Dựng lại `CustomerCareDB_Test` sạch từ bản sao `01 → 02 → 03 → 05 → 06` (không sửa file gốc).
- Đọc lại `docs/design.md` mục 2 (màu/font/badge), 6.10, 6.11, 6.13 trước khi viết `.cshtml`.
- Chụp lại hành vi hiện tại của `/care`, `/portal/care`, dashboard khối "việc chăm sóc", chuông
  "việc chăm sóc đến hạn", `/reports/care` để so sánh hồi quy sau khi đổi.

## Bước 1 - SQL: `database/07_CareEnhancement.sql`

1. Chép file anh gửi vào repo, **giữ `USE CustomerCareDB;`** như file 06 (bản sao test đổi tên DB),
   sửa header thứ tự chạy.
2. Bảy việc sửa ở `requirements.md` mục 2.1:
   - đổi `50026` → `50040` cho "Invalid care type" (2 chỗ trong `sp_AddCareTask`, 1 chỗ `sp_CompleteCare`);
   - thêm guard `IF NOT EXISTS (SELECT 1 FROM inserted) RETURN;` đầu `trg_Feedback_History` (lỗi 217);
   - thêm grant `role_Sales` cho `CUSTOMER_SURVEY`, `SLA_POLICY`, `CARE_POLICY`, `vw_FeedbackSla`,
     `vw_SatisfactionScores`, `vw_PendingSurvey`;
   - thêm `vw_PendingSurvey` (chỉ việc `Done` loại `Survey` trong 90 ngày, chưa có `CUSTOMER_SURVEY`),
     grant cho cả ba vai trò;
   - thêm điều kiện `ScheduledDate >= hôm nay` khi `sp_GenerateCareTasks` ghi việc (G6).
3. Chạy **hai lần liên tiếp** trên `CustomerCareDB_Test`; kiểm tra sau lần 2: không bảng/cột nhân đôi,
   `CARE_RULE` vẫn 8 dòng, không việc nào sinh trùng.
4. Smoke bằng SQL (đúng khối smoke test cuối file): `sp_RunCareJobs` 2 lần, `sp_CompleteCare` có hẹn
   lần sau, `sp_SubmitSurvey` CSAT 1 sinh phản hồi ưu tiên 1, `sp_CareKpiReport`, `sp_CareDashboard`.
5. Cập nhật `database/init.sh`, `README.md` (7 file SQL), `.agents/skills/ccm-database/references/schema.md`
   (mục "Care enhancement (file 07)": bảng, cột, view, proc, trigger, mã lỗi 50032–50040).

## Bước 2 - Scaffold lại model

```powershell
dotnet ef dbcontext scaffold "Name=ConnectionStrings:DefaultConnection" Microsoft.EntityFrameworkCore.SqlServer `
  --project src/CcmWeb --context ApplicationDbContext --context-dir Models/EF `
  --output-dir Models/Entities --no-onconfiguring --force
```

Sau scaffold, thêm vào `ApplicationDbContext.Custom.cs` `UseSqlOutputClause(false)` cho mọi bảng có
trigger: `CARE`, `CONTACT`, `FEEDBACK`, `CUSTOMER_SURVEY`, `CUSTOMER`, `CONTRACT`, `CONTRACT_DETAIL`,
`MESSAGE` (những cái đã có thì giữ). Kiểm tra tên `DbSet` mới: `CareRules`, `CarePolicies`, `SlaPolicies`,
`CustomerContactPersons`, `CustomerSurveys`, `FeedbackHistories`, `VwMyCareTasks`, `VwCareAlerts`,
`VwCustomerHealths`, `VwNeglectedCustomers`, `VwFeedbackSlas`, `VwPendingSurveys`, `VwSatisfactionScores`.

**Điểm gãy phải sửa ngay sau scaffold** (biên dịch): `CARE.EmployeeId`/`CareDate` thành nullable →
`CareService`, `CustomerService`, `CustomerPortalService`, `DashboardService`, `NotificationService`,
`ReportService` và các `record` trong `CareViewModels` phải xử lý `null`.

## Bước 3 - Hằng số và dịch lỗi

| Tệp | Nội dung |
|---|---|
| `Helpers/Utils.cs` | nhánh `>= 50032 and <= 50040 => ProcedureErrorKey(number)` + 8 key mới (mục 4 requirements) |
| `Helpers/WorkConstants.cs` | `CareStatus` (`Planned/Done/Cancelled`), `CareRuleEvent`, `FeedbackChannel`, `SurveySource`, `EscalationLevel`, `ContactDirection`, `CustomerHealth` (Tốt/Cần chú ý/Nguy cơ), `ScheduleStatus` giữ nguyên |

## Bước 4 - Service

| Tệp | Việc |
|---|---|
| `Services/ICareService.cs` + `CareService.cs` | Viết lại: `GetScheduleAsync` (`vw_CareSchedule`), `GetMyTasksAsync` (`vw_MyCareTasks`, lọc người được giao), `SearchLogAsync` (`Status='Done'`, hiển thị cả việc huỷ nếu lọc), `CreateTaskAsync` (`sp_AddCareTask`), `CompleteAsync` (`sp_CompleteCare`), `RescheduleAsync`, `CancelAsync`, `GetNeglectedAsync`, `GetHealthAsync`; bỏ hẳn `db.Cares.Add` |
| `Services/ISurveyService.cs` + `SurveyService.cs` | `GetPendingAsync(customerId)`, `GetHistoryAsync(customerId)`, `SubmitAsync` (`sp_SubmitSurvey`), `GetByCustomerAsync` (cho tab chi tiết khách) |
| `Services/IContactPersonService.cs` + `ContactPersonService.cs` | Danh sách / thêm / sửa / ngừng người đầu mối; kiểm tra cùng khách |
| `Services/FeedbackService.cs` | Đọc `vw_FeedbackSla` cho thẻ SLA; đọc `FEEDBACK_HISTORY`; tạo phản hồi để CSDL điền hạn (không ghi `DueDate`, không ghi `EscalationLevel`) |
| `Services/ContactService.cs` | Thêm `Direction` + 4 liên kết khi ghi liên hệ |
| `Services/CustomerService.cs` | Bỏ truy vấn "hẹn lần sau" từ `vw_CareSchedule`, thay bằng việc `Planned` gần nhất (đọc `CARE` lọc `Status='Planned'`) |
| `Services/CustomerPortalService.cs` | `/portal/care` chỉ lấy `Status='Done'`; thêm dữ liệu khảo sát cho trang chủ portal |
| `Services/DashboardService.cs` | Khối "việc chăm sóc" đọc `vw_MyCareTasks` (việc của chính người xem) + số liệu mới của `sp_DashboardSummary` (5 cột thêm) |
| `Services/NotificationService.cs` | Nhóm nhân viên thay bằng `vw_CareAlerts` (việc quá hạn/hôm nay, phản hồi quá hạn cấp 1–2, khảo sát điểm thấp); thêm nhóm portal "Khảo sát đang chờ" từ `vw_PendingSurvey` |
| `Services/ReportService.cs` | Thêm `sp_CareKpiReport`, `sp_CareDashboard`; giữ `sp_MonthlyCareStats` cho tab cũ |
| `Services/CareJobService.cs` (mới) | `BackgroundService`: chạy `sp_RunCareJobs` lúc khởi động + mỗi 24 giờ, log kết quả, không làm app chết nếu job lỗi; đăng ký ở `Program.cs` cạnh `ContractExpiryService`/`ChatJobService` |

## Bước 5 - ViewModel

`Models/ViewModels/CareViewModels.cs` (mở rộng), `CareTaskViewModels.cs` (mới: form tạo việc, form hoàn
tất, form đổi hạn/huỷ), `SurveyViewModels.cs` (mới), `ContactPersonViewModels.cs` (mới),
`FeedbackViewModels.cs` (thêm `SlaCard`, `HistoryRow`), `ReportViewModels.cs` (thêm `CareKpiViewModel`).

## Bước 6 - Controller

| Tệp | Action |
|---|---|
| `CareController.cs` | `GET /care` (3 tab), `GET/POST /care/create` (tạo việc hoặc hoàn tất), `POST /care/{id}/complete`, `POST /care/{id}/reschedule`, `POST /care/{id}/cancel`, `GET /care/insights` |
| `CustomersController.cs` | `GET /customers/{id}` thêm dữ liệu 2 tab mới; `GET/POST /customers/{id}/people`, `POST /customers/{id}/people/{personId}/edit`, `POST .../deactivate` |
| `FeedbacksController.cs` | `Details` nạp SLA + lịch sử; không cho sửa hạn trực tiếp nếu đã có SLA |
| `ContactsController.cs` | Form thêm chiều + liên kết |
| `ReportsController.cs` | `GET /reports/care?tab=kpi`, `GET /reports/care/kpi/export` |
| `PortalController.cs` | `GET /portal/surveys`, `GET/POST /portal/surveys/{careId:int}` |
| `Program.cs` | đăng ký `CareJobService` |

Quyền: `CareController` `[Authorize(Roles = Manager, Sales, Support)]` cho phần đọc, `Manager, Support`
cho hành động ghi; `PortalController` theo policy `Customer` như hiện tại.

## Bước 7 - View (mỗi trang tách partial, không `Html.Raw`, không `alert()`)

```
Views/Care/Index.cshtml                    (khung + tab)
  _ScheduleTab.cshtml  _MyTasksTab.cshtml  _LogTab.cshtml
  _CareTaskRow.cshtml  _CareTaskActions.cshtml  _CompleteTaskDialog.cshtml
  _RescheduleDialog.cshtml  _CancelTaskDialog.cshtml  _StartTaskDialog.cshtml
  _LogFilterBar.cshtml (sửa)  _CareLogTable.cshtml (sửa)  _ScheduleEmpty.cshtml
Views/Care/Insights.cshtml  _NeglectedTab.cshtml  _HealthTab.cshtml  _HealthBadge.cshtml
Views/Customers/Details.cshtml (thêm 2 tab)
  _TabCare.cshtml  _TabPeople.cshtml  _PersonForm.cshtml  _PersonRow.cshtml
Views/Feedbacks/Details.cshtml  _FeedbackSlaCard.cshtml  _FeedbackHistory.cshtml
Views/Contacts/_Form.cshtml (sửa)
Views/Reports/Care.cshtml  _CareKpiTab.cshtml  _CareMonthlyTab.cshtml
Views/Portal/Surveys.cshtml  _SurveyList.cshtml  _SurveyForm.cshtml  _SurveyThanks.cshtml
Views/Portal/Index.cshtml  _PortalSurveyCard.cshtml (mới)  _PortalTodo.cshtml (sửa)
Views/Shared/_Layout.cshtml  (chuông: nhóm mới)
```

## Bước 8 - Resource VI + EN

Khoảng 150 key mới, nhóm tiền tố: `CareTask_*`, `CareStatus_*`, `CareRule_*`, `Survey_*`, `Sla_*`,
`Escalation_*`, `ContactPerson_*`, `Health_*`, `Neglected_*`, `Bell_CareAlert_*`, `Bell_PortalSurvey`,
`Report_CareKpi_*`, `Error_Care*`, `Error_Survey*`, `Error_LinkWrongCustomer`, `Error_DateInPast`,
`Error_ContactPersonInvalid`. Ghi **UTF-8 no-BOM**, VI + EN cùng lúc, mã hoá giá trị (`Planned` →
"Đã lên kế hoạch", `Inbound` → "Khách liên hệ", `Gold` → "Vàng"…). Ngày `dd/MM/yyyy`, số căn phải.

## Bước 9 - Kiểm thử (SQL Server thật, DB `CustomerCareDB_Test`, ghi `test-results.md`)

| Mã | Nội dung | Kết quả mong đợi |
|---|---|---|
| T01 | Chạy `07` lần 1 rồi lần 2 trên DB sạch | Cả hai lần 0 lỗi; không nhân đôi cột/bảng/dữ liệu seed |
| T02 | Migration: khách có `NextAppointmentDate` cũ | Sinh đúng 1 việc `Planned` cho mỗi khách, `AssignedEmployeeID` = người của bản ghi cũ |
| T03 | `sp_AddCareTask` ngày quá khứ | Lỗi 50040/50034 → câu tiếng Việt đúng, không lộ SQL |
| T04 | `sp_AddCareTask` rồi `sp_CompleteCare` có hẹn lần sau | Việc cũ `Done` có `CareDate`+`EmployeeID`, sinh việc mới `Planned`, cùng transaction |
| T05 | `sp_CompleteCare` trên việc đã `Done` | Lỗi 50033 |
| T06 | `sp_CancelCare` không lý do / có lý do | 50038 / `Cancelled` + `CancelReason` |
| T07 | `sp_RescheduleCare` việc `Done` | 50033 |
| T08 | `CARE` vi phạm hình dạng (`Planned` không có ngày, `Done` thiếu `EmployeeID`) | CHECK chặn |
| T09 | `SatisfactionScore` trên việc `Planned` hoặc loại không khảo sát | `CHK_Care_ScoreDone` / 50025 |
| T10 | `sp_RunCareJobs` 2 lần trên dữ liệu mẫu | Lần 2 không sinh thêm dòng (`UX_Care_RuleEvent`) |
| T11 | Việc sinh tự động không có ngày quá khứ | Không có `ScheduledDate < hôm nay` mới sinh |
| T12 | Ngưng khách (`sp_SetCustomerStatus`) | Mọi việc `Planned` → `Cancelled`, `CancelReason='CustomerDeactivated'` |
| T13 | `sp_SubmitSurvey` CSAT 1 | Sinh `FEEDBACK` `Complaint`, `Priority=1`, `Channel='Survey'`, `DueDate` do SLA điền |
| T14 | `sp_SubmitSurvey` CSAT 4 | Không sinh phản hồi |
| T15 | Gửi khảo sát 2 lần cho cùng `CareID` / 2 nguồn | 50037 / 50036 |
| T16 | `sp_SubmitSurvey` cho việc của khách khác | 50036 |
| T17 | `sp_EscalateOverdueFeedback` với hạn hôm qua / -3 ngày | Cấp 1 / cấp 2 đúng, chạy lại không tăng cấp |
| T18 | Phản hồi mới không nhập hạn | `DueDate` = `CreatedTime + ResolveHours`; gán người lần đầu điền `FirstResponseTime` |
| T19 | `FEEDBACK_HISTORY` | Có dòng khi tạo, khi đổi trạng thái, khi đổi người; có `ChangedByEmployeeID` đúng người đăng nhập |
| T20 | `sp_CareKpiReport`, `sp_CareDashboard` | Trả số liệu, không lỗi với năm không có dữ liệu |
| T21 | `sp_DashboardSummary` trên app | Dashboard vẫn hiện đủ 8 chỉ số cũ + 5 chỉ số mới (không vỡ) |
| T22 | `vw_CareSchedule` sau khi ghi chăm sóc bằng app + hẹn lần sau | Việc hẹn xuất hiện ở tab Lịch (đây là lỗi hồi quy chính) |
| T23 | `/care` 3 tab với `david` (Support) | Lịch/Việc của tôi/Nhật ký đúng dữ liệu; nhật ký **không** lẫn việc `Planned` |
| T24 | `/care` với `kevin` (Sales) | Chỉ đọc; không thấy nút tạo/hoàn tất/huỷ (kể cả gọi thẳng URL → 403) |
| T25 | `/care/insights` | Danh sách bỏ quên + điểm sức khoẻ khớp truy vấn SQL; badge có chữ + màu |
| T26 | `/customers/{id}` 2 tab mới | Việc đang mở, lịch sử `Done`, khảo sát, người đầu mối; thêm/sửa/ngừng người đầu mối |
| T27 | Người đầu mối của khách khác gắn vào việc chăm sóc | 50039 |
| T28 | `/portal/surveys` (`abc`) | Chỉ khảo sát của mình; gửi CSAT 1 → khách thấy "đã gửi", nhân viên thấy phản hồi mới |
| T29 | `/portal/care` | Chỉ việc `Done` của mình, không có việc `Planned`, không có ghi chú nội bộ |
| T30 | Chuông nhân viên + chuông khách | Nhóm việc quá hạn/hôm nay, phản hồi quá hạn cấp 1–2, khảo sát chờ; bấm vào đúng trang |
| T31 | Job khởi động | Log có `sp_RunCareJobs` chạy lúc app lên; lỗi job không làm app chết |
| T32 | XSS + tiếng Việt có dấu ở nội dung việc, nhận xét khảo sát, tên người đầu mối | Render an toàn, không vỡ layout; CSV xuất đúng UTF-8 |
| T33 | Hồi quy M01–M12 | `/contracts`, `/feedbacks`, `/service-requests`, `/inbox`, `/portal/chat`, báo cáo, dashboard vẫn chạy |

Ngoài ra chạy `dotnet test` (xUnit) và thêm unit test cho `TranslateSqlError` với 50032–50040.

## Rủi ro và cách xử lý

| Rủi ro | Cách xử lý |
|---|---|
| `vw_CareSchedule` đổi nghĩa làm mất lịch hẹn cũ (lỗi hồi quy T22) | Bước 4 chuyển `/care/create` sang proc **trước khi** chạy app trên DB mới; test T22 là bắt buộc |
| Scaffold lại làm gãy biên dịch nhiều nơi | Làm Bước 2 sớm, sửa hết lỗi biên dịch rồi mới viết màn mới |
| Job sinh hàng loạt việc khi bật lần đầu | `ScheduledDate` không ở quá khứ (G6), chạy thử trên DB test trước |
| File 07 chạy nửa đường thì hỏng | Chỉ chạy trên DB test dựng lại từ đầu; header ghi rõ "hỏng thì dựng lại 01→06 rồi chạy lại" |
| Khối lượng chữ VI/EN lớn | Làm resource cùng lúc với từng view, không để cuối |
| Báo cáo/dashboard đổi số | Chụp số liệu trước khi đổi, so sánh sau (T21, T33) |

## Thứ tự bàn giao

1. Bước 1–2 xong → báo "SQL + model sẵn sàng", chưa mở màn mới.
2. Bước 3–6 xong → báo "nghiệp vụ chạy được", kèm danh sách màn đã nối.
3. Bước 7–8 xong → báo "UI xong", chờ duyệt vào vòng test.
4. Bước 9 → `test-results.md`, `bug-report.md` (nếu có), `report.md`.
