# M14 - Nâng cấp chăm sóc khách hàng (vòng đời việc, tự động hoá, SLA, khảo sát)

Trạng thái: **chờ anh duyệt** (chưa viết mã nguồn). Duyệt `requirements.md` + `plan.md` này một lần,
sau đó em triển khai theo đúng `plan.md`.

- Ngày lập: 2026-12-02
- Nguồn nghiệp vụ: file `07_CareEnhancement.sql` anh gửi (1.176 dòng, đang ở `C:\Users\V.Phat\Downloads`)
  + bảng so sánh "Đang có / Sau file 07".
- Tài liệu nền: `docs/hien-trang-nghiep-vu.md`, `docs/design.md` mục 6.10 (chăm sóc), 6.11 (phản hồi),
  6.13 (báo cáo), skill `ccm-database`, `ccm-mvc-architecture`, `ccm-web-ui`, `ccm-language`.

## 0. Vì sao làm

Hôm nay `CARE` chỉ là **sổ ghi việc đã làm**: một dòng = một lần chăm sóc đã xong, `NextAppointmentDate`
là "lời hẹn" duy nhất và chỉ đọc được ở bản ghi mới nhất của mỗi khách. Hệ quả:

- Không ai biết **khách nào đang bị bỏ quên**; việc chăm sóc phụ thuộc vào trí nhớ nhân viên.
- Không có khái niệm "việc đã lên kế hoạch", "việc quá hạn", "việc được giao cho ai".
- Phản hồi có `DueDate` nhập tay, leo thang chỉ hiện trên chuông, không lưu cấp.
- Khảo sát hài lòng chỉ là một cột điểm do nhân viên gõ; khách không tự trả lời được.
- Báo cáo chăm sóc chỉ có số lần và điểm trung bình.

M14 biến chăm sóc thành **hệ thống tự giao việc – nhắc việc – đo kết quả**, đúng tinh thần
"CSDL giữ nghiệp vụ": quy tắc sinh việc, hình dạng dữ liệu, SLA, điểm sức khoẻ đều nằm trong CSDL.

## 1. Mục tiêu

1. `CARE` có vòng đời **`Planned → Done | Cancelled`**, có người được giao, ngày dự kiến, liên kết
   hợp đồng / phản hồi / người đầu mối; một khách có nhiều việc cùng lúc.
2. **Tự sinh việc** theo 8 quy tắc (nhắc gia hạn 60/30/7 ngày, chào mừng sau hiệu lực, khảo sát sau
   hiệu lực, hỏi thăm sau phản hồi, sinh nhật, định kỳ theo hạng khách) — chạy lại không sinh trùng.
3. **Đo được**: danh sách khách bị bỏ quên, điểm sức khoẻ khách, tỉ lệ đúng hạn, NPS, tỉ lệ đạt SLA,
   tỉ lệ gia hạn.
4. **Khảo sát do khách tự trả lời** (CSAT 1–5 + NPS 0–10); điểm CSAT ≤ 2 tự sinh phản hồi khiếu nại
   ưu tiên cao.
5. Phản hồi có **hạn tự tính theo SLA**, có **cấp leo thang lưu trong CSDL**, có **lịch sử** đổi trạng
   thái / người xử lý.
6. Khách doanh nghiệp có **nhiều người đầu mối**; liên hệ – chăm sóc – phản hồi **liên kết được** với
   nhau và với hợp đồng; timeline khách có thêm `Chat` và `Survey`.

**Không thay đổi**: hợp đồng, hoá đơn, thanh toán, chat (chat chỉ được thêm vào timeline).
Các cột mà màn hình cũ đang đọc (`vw_CareSchedule`, `sp_MonthlyCareStats`, `sp_DashboardSummary`)
giữ nguyên tên và kiểu.

## 2. Phạm vi

### 2.1. CSDL - `database/07_CareEnhancement.sql` (chuyển từ file anh gửi vào repo)

| Loại | Đối tượng |
|---|---|
| Bảng mới | `CARE_RULE`, `CARE_POLICY`, `SLA_POLICY`, `CUSTOMER_CONTACT_PERSON`, `CUSTOMER_SURVEY`, `FEEDBACK_HISTORY` |
| Cột mới trên `CARE` | `Status`, `AssignedEmployeeID`, `ScheduledDate`, `ContractID`, `FeedbackID`, `ContactPersonID`, `RuleID`, `SourceKey`, `CancelReason`; `EmployeeID`/`CareDate` cho phép NULL |
| Cột mới trên `CONTACT` | `Direction`, `CareID`, `ContractID`, `FeedbackID`, `ContactPersonID` |
| Cột mới trên `FEEDBACK` | `Channel`, `FirstResponseTime`, `EscalationLevel` |
| Hàm / view | `fn_BirthdayInYear`, `vw_SatisfactionScores`, `vw_CareSchedule` (đổi nghĩa), `vw_MyCareTasks`, `vw_InteractionHistory` (thêm `Chat`/`Survey`), `vw_NeglectedCustomers`, `vw_FeedbackSla`, `vw_CareAlerts`, `vw_CustomerHealth` |
| Thủ tục | `sp_AddCareTask`, `sp_CompleteCare`, `sp_RescheduleCare`, `sp_CancelCare`, `sp_SubmitSurvey`, `sp_GenerateCareTasks`, `sp_RunCareJobs`, `sp_EscalateOverdueFeedback`, `sp_CareKpiReport`, `sp_CareDashboard`; tạo lại `sp_MonthlyCareStats`, `sp_DashboardSummary` |
| Trigger | `trg_Care_ValidateLinks`, `trg_Contact_ValidateLinks`, `trg_Customer_CancelCareOnDeactivate`, `trg_Feedback_SetDueBySLA`, `trg_Feedback_History`, `trg_Survey_LowScore`; tạo lại `trg_Customer_PreventDelete` |
| Dữ liệu mẫu | 8 `CARE_RULE`, 4 `CARE_POLICY`, 3 `SLA_POLICY` |

**Bảy việc phải sửa trong file 07 trước khi đưa vào repo** (đã phân tích ở lượt trao đổi trước):

1. **Giữ `USE CustomerCareDB;` giống file 06** (không bỏ như dự kiến ban đầu): bỏ `USE` thì
   `sqlcmd` chạy trong `master` và hỏng ngay dòng đầu; cách chạy test đúng quy ước là dùng **bản sao**
   đổi tên DB, y như `01`/`06` đang làm.
2. Đổi mã `50026` của "Invalid care type" trong `sp_AddCareTask` / `sp_CompleteCare` sang
   **50040**, vì app đang map `50026 → Error_CareTypeInUse` (nghĩa khác).
3. Ghi rõ trong header thứ tự chạy `01 → 02 → 03 → 04 → 05 → 06 → 07` và yêu cầu file 06.
4. Giữ guard `SET NOEXEC` nhưng tách `SET NOEXEC OFF` ra **trước** mục 5 và kiểm tra lại trên DB đã
   có `CARE.Status` (chạy 2 lần liên tiếp không lỗi).
5. Bổ sung grant còn thiếu cho `role_Sales`: `SELECT` trên `CUSTOMER_SURVEY`, `SLA_POLICY`,
   `CARE_POLICY`, `vw_FeedbackSla`, `vw_SatisfactionScores`, `vw_PendingSurvey`. (Hiện `app_ccm` chỉ
   là `role_Manager` nên app không bị chặn; grant để CSDL nhất quán với ma trận quyền.)
6. Thêm **một view nhỏ** `vw_PendingSurvey` (khách còn khảo sát chưa trả lời, giới hạn 90 ngày gần
   nhất). File 07 gốc chưa có view này, mà portal cần biết "khảo sát nào đang chờ tôi".
7. **`trg_Feedback_History` phải mở đầu bằng `IF NOT EXISTS (SELECT 1 FROM inserted) RETURN;`** —
   trigger AFTER vẫn chạy khi câu lệnh không đổi dòng nào; thiếu guard này thì trigger tự gọi lại
   chính nó qua `trg_Feedback_FillResolvedDate` và nổ lỗi 217 ở mức lồng 32 (đã gặp thật khi chạy thử,
   xem `bug-report.md` B01).

### 2.2. Màn hình nội bộ

| Màn | Đường dẫn | Thay đổi |
|---|---|---|
| Chăm sóc | `/care` | 3 tab: **Lịch** (`vw_CareSchedule` = việc `Planned` ≤ 7 ngày), **Việc của tôi** (`vw_MyCareTasks`), **Nhật ký** (`CARE` lọc `Status='Done'`). Thêm nút Ghi nhận / Đổi hạn / Huỷ việc |
| Ghi nhận chăm sóc | `/care/create` | Chuyển sang `sp_AddCareTask` (tạo việc) và `sp_CompleteCare` (hoàn tất + hẹn lần sau) — **không `INSERT` thẳng vào `CARE` nữa** |
| Đổi hạn việc | `POST /care/{id}/reschedule` | `sp_RescheduleCare`, hộp thoại xác nhận |
| Huỷ việc | `POST /care/{id}/cancel` | `sp_CancelCare`, bắt buộc lý do, hộp thoại xác nhận |
| Khách bị bỏ quên | `/care/insights?tab=neglected` | `vw_NeglectedCustomers`: quá hạn bao nhiêu ngày, hạng khách, nút "Tạo việc" |
| Sức khoẻ khách | `/care/insights?tab=health` | `vw_CustomerHealth`: điểm, mức Tốt / Cần chú ý / Nguy cơ |
| Chi tiết khách | `/customers/{id}` | Thêm tab **Chăm sóc** (việc đang mở + lịch sử `Done` + khảo sát) và tab **Người đầu mối** |
| Người đầu mối | `/customers/{id}/people` (+ create/edit/deactivate) | CRUD `CUSTOMER_CONTACT_PERSON` (chức danh, email, điện thoại, ghi chú, đang liên hệ) |
| Phản hồi | `/feedbacks/{id}` | Thẻ SLA: hạn xử lý, hạn phản hồi lần đầu, cấp leo thang, đã đạt/đã vi phạm; khối **Lịch sử** từ `FEEDBACK_HISTORY` |
| Liên hệ | `/contacts/create` | Thêm chiều `Inbound`/`Outbound` + chọn liên kết hợp đồng / việc chăm sóc / phản hồi / người đầu mối |
| Báo cáo chăm sóc | `/reports/care?tab=kpi` | Thêm tab **Chỉ số**: đúng hạn, NPS, tỉ lệ đạt SLA, tỉ lệ gia hạn (`sp_CareKpiReport`), tổng quan (`sp_CareDashboard`), xuất CSV |

### 2.3. Cổng khách hàng

| Màn | Đường dẫn | Nội dung |
|---|---|---|
| Khảo sát của tôi | `/portal/surveys` | Danh sách khảo sát đang chờ (từ `vw_PendingSurvey`, chỉ 90 ngày gần nhất) + đã trả lời |
| Trả lời khảo sát | `/portal/surveys/{careId}` (GET/POST) | CSAT 1–5, NPS 0–10, nhận xét; gọi `sp_SubmitSurvey` |
| Lịch sử chăm sóc | `/portal/care` | Chỉ hiện việc `Done` của chính khách, thêm cột kết quả; không lộ ghi chú nội bộ |
| Trang chủ portal | `/portal` | Thẻ "Khảo sát đang chờ" + chuông nhóm "Khảo sát" |

### 2.4. Chuông và việc tự động

| Việc | Nhịp | Nội dung |
|---|---|---|
| `sp_RunCareJobs` | Lúc khởi động + mỗi 24 giờ | Sinh việc theo quy tắc, leo thang phản hồi quá hạn. Đăng ký trong hosted service mới `CareJobService` (tách khỏi `ContractExpiryService`) |
| Chuông nhân viên | Theo yêu cầu | Thay nhóm "việc chăm sóc đến hạn" hiện tại (đọc `vw_CareSchedule`) bằng `vw_CareAlerts`: việc quá hạn / hôm nay, phản hồi quá hạn cấp 1–2, khảo sát điểm thấp |
| Chuông khách | Theo yêu cầu | Thêm nhóm "Khảo sát đang chờ" (tính từ `vw_PendingSurvey`) |

Không thêm bảng `NOTIFICATION`; chuông vẫn tính từ dữ liệu như M05/M12.

## 3. Quy tắc nghiệp vụ (do CSDL giữ, app không được làm khác)

1. **Hình dạng dòng `CARE`**: `Planned` phải có `ScheduledDate` + `AssignedEmployeeID` và **không** có
   `CareDate`/`EmployeeID`; `Done` phải có `CareDate` + `EmployeeID`; `Cancelled` phải có lý do.
2. **Điểm hài lòng** chỉ tồn tại khi `Status='Done'` và loại chăm sóc có `RequiresSurvey=1` (50025).
3. **Một việc do quy tắc sinh ra chỉ tồn tại một lần** cho mỗi (quy tắc, khách, sự kiện) —
   `UX_Care_RuleEvent` với `SourceKey`.
4. **Ngưng khách** → tự huỷ mọi việc `Planned` của khách (`CancelReason = 'CustomerDeactivated'`).
5. **Liên kết chéo** (hợp đồng / phản hồi / người đầu mối / việc chăm sóc) phải cùng một khách (50039).
6. **Hạn phản hồi** do `SLA_POLICY` quyết (`FirstResponseHours`, `ResolveHours`); `FirstResponseTime`
   = lúc gán người xử lý lần đầu; leo thang cấp 1 khi quá hạn, cấp 2 khi quá 2 ngày.
7. **CSAT ≤ 2** → tự sinh `FEEDBACK` loại `Complaint`, ưu tiên 1, kênh `Survey`.
8. **Mỗi khảo sát tối đa một nguồn** (việc chăm sóc / phản hồi / yêu cầu dịch vụ) và mỗi nguồn chỉ
   một khảo sát (50036/50037).
9. **Không xoá cứng** khách, việc chăm sóc, phản hồi; chỉ huỷ / đổi trạng thái.
10. Mọi thao tác đi qua thủ tục ở mục 2.1; app không `INSERT/UPDATE` thẳng vào `CARE`,
    `CUSTOMER_SURVEY`, `FEEDBACK_HISTORY`, không ghi `CARE.Status`.

## 4. Dịch lỗi và ngôn ngữ

| Mã | Nghĩa | Key |
|---|---|---|
| 50032 | Không tìm thấy việc chăm sóc | `Error_CareTaskNotFound` |
| 50033 | Chỉ việc `Planned` mới hoàn tất/đổi hạn/huỷ được | `Error_CareTaskNotPlanned` |
| 50034 | Ngày không được ở quá khứ | `Error_DateInPast` |
| 50035 | Người đầu mối không thuộc khách này / đã ngừng | `Error_ContactPersonInvalid` |
| 50036 | Khảo sát sai nguồn hoặc nhiều nguồn | `Error_SurveySourceInvalid` |
| 50037 | Nguồn này đã có khảo sát | `Error_SurveyExists` |
| 50038 | Thiếu lý do | `Error_ReasonRequired` (dùng lại) |
| 50039 | Liên kết thuộc khách khác | `Error_LinkWrongCustomer` |
| 50040 | Loại chăm sóc không hợp lệ | `Error_CareTypeInvalid` |

`Utils.TranslateSqlError` mở rộng khoảng `50032–50040`; giữ nguyên 50001–50031 và 50050–50059.
Mọi chữ mới đi qua `SharedResource.resx` + `SharedResource.en.resx`, VI mặc định, không `Html.Raw`,
không `alert()`, toast qua `_ActionMessage`/`window.ccmToast`, xác nhận qua `_ConfirmDialog`.

## 5. Giả định và quyết định đã chọn (cần anh xác nhận)

| # | Quyết định | Lý do |
|---|---|---|
| G1 | **Sales chỉ đọc** phần việc chăm sóc (`vw_MyCareTasks`, `vw_CareSchedule`, `vw_CustomerHealth`), Support/Manager mới tạo/hoàn tất/huỷ | Giữ đúng ma trận quyền hiện tại: Sales "chăm sóc: chỉ xem" |
| G2 | **Không làm màn quản trị `CARE_RULE` / `CARE_POLICY` / `SLA_POLICY`** trong M14; quy tắc và chính sách do SQL seed, Manager sửa bằng SQL khi cần | File 07 không có thủ tục quản trị các bảng này; thêm màn sẽ là phạm vi mới. Nếu anh muốn, tách M15 |
| G3 | "Việc của tôi" là **tab thứ hai của `/care`**, không phải trang riêng | Giữ sitemap gọn, dùng lại bộ lọc/phân trang sẵn có |
| G4 | Khảo sát chỉ mời từ **việc chăm sóc loại `Survey`** ở giai đoạn này; khảo sát theo phản hồi / yêu cầu dịch vụ để `sp_SubmitSurvey` hỗ trợ nhưng chưa có màn mời | File 07 cho phép 3 nguồn; làm đủ 3 màn mời là vượt phạm vi |
| G5 | Việc tự sinh giao cho **người phụ trách khách** (`CUSTOMER.OwnerEmployeeID`), nếu trống thì để Manager phân công lại | Cột đã có; không thêm bảng phân công |
| G6 | `ScheduledDate` của việc sinh tự động **không được ở quá khứ** (job bỏ qua mốc đã trôi) | Tránh đổ một loạt việc "quá hạn" giả khi bật job lần đầu |

## 6. Định nghĩa hoàn thành (Definition of Done)

- `database/07_CareEnhancement.sql` nằm trong repo, chạy được **hai lần liên tiếp** trên
  `CustomerCareDB_Test` dựng từ `01 → 06`, không lỗi; `init.sh`, `README.md`, `schema.md` cập nhật.
- Không còn chỗ nào trong app `INSERT/UPDATE` trực tiếp `CARE`, `CUSTOMER_SURVEY`, `FEEDBACK_HISTORY`.
- Tất cả màn ở mục 2.2–2.4 chạy được với 3 vai trò, đúng quyền; portal chỉ thấy dữ liệu của mình.
- Job chạy lúc khởi động và 24 giờ; chạy lại không sinh trùng; chuông có nhóm mới.
- `dotnet build` 0 lỗi, `dotnet test` xanh, và **toàn bộ test case T01–T32 ở `plan.md` PASS**
  trên SQL Server thật (FAIL/BLOCKED ghi trung thực vào `test-results.md`).
- Không hồi quy: M01–M12 vẫn chạy (đặc biệt `/care`, `/portal/care`, dashboard, chuông, báo cáo).

## 7. Ngoài phạm vi

Khuyến mãi/ưu đãi, giảm giá trên hợp đồng, gửi email/SMS/Zalo, cổng thanh toán online, màn quản trị
quy tắc chăm sóc, chat nhóm/đính kèm, realtime, nhiều chi nhánh, tồn kho. Những mục này nếu làm sẽ
tách module riêng và xin duyệt trước.
