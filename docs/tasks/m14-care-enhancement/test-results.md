# M14 - Kết quả kiểm thử

Ngày chạy: 03/12/2026. Môi trường: SQL Server `localhost\SQLEXPRESS`, cơ sở dữ liệu thật
`CustomerCareDB_Test` (SQL, dựng lại sạch 01→07) và `CustomerCareDB` (áp file 07 lần đầu trong
vòng này), ứng dụng chạy tại `http://localhost:5199`.

Quy ước: **PASS** = đã chạy và thấy đúng; **PARTIAL** = chạy được nhưng chưa chứng minh đủ mọi ý
của ca; **FAIL** = chạy và sai; **NOT RUN** = chưa chạy. Không đánh dấu PASS cho ca chưa chạy.

## Kết quả

| Ca | Nội dung | Kết quả | Bằng chứng |
|---|---|---|---|
| T01 | Chạy `07` lần 1 rồi lần 2 trên DB sạch | PASS | Hai lần liên tiếp 0 lỗi trên `CustomerCareDB_Test`; không nhân đôi bảng/cột/dữ liệu seed |
| T02 | Migration khách có `NextAppointmentDate` cũ | PASS | Sinh việc `Planned`, `AssignedEmployeeID` lấy từ người của bản ghi cũ; 16→21 việc |
| T03 | `sp_AddCareTask` ngày quá khứ / loại không hợp lệ | PASS | SQL trả 50034 / 50040; form app báo câu tiếng Việt và giữ dữ liệu đã nhập |
| T04 | `sp_AddCareTask` rồi `sp_CompleteCare` có hẹn lần sau | PASS | Việc cũ `Done` có `CareDate` + người làm; sinh việc mới `Planned` (dev: Care 22 → Care 30) |
| T05 | `sp_CompleteCare` trên việc đã `Done` | PASS | Mã 50033 |
| T06 | `sp_CancelCare` không lý do / có lý do | PASS | 50038; sau đó `Cancelled` + `CancelReason='Test reason'` |
| T07 | `sp_RescheduleCare` việc `Done` | PASS | Mã 50033 |
| T08 | `CARE` vi phạm hình dạng (`Planned` không ngày) | PASS | CHECK chặn, mã 547 |
| T09 | Điểm hài lòng trên việc `Planned` | PASS | CHECK chặn, mã 547 |
| T10 | `sp_RunCareJobs` 2 lần | PASS | Lần 2 không sinh thêm dòng (`UX_Care_RuleEvent`); `PastDated=0` |
| T11 | Việc tự sinh không có ngày quá khứ | PASS | Không có `ScheduledDate < hôm nay` mới sinh |
| T12 | Ngưng khách (`sp_SetCustomerStatus`) | PASS | Việc `Planned` → `Cancelled`, `CancelReason='CustomerDeactivated'`; bật lại không hồi sinh việc |
| T13 | `sp_SubmitSurvey` CSAT 1 | PASS | Sinh `FEEDBACK` `Complaint`, `Priority=1`, `Channel='Survey'` |
| T14 | `sp_SubmitSurvey` CSAT 4 | PASS | Không sinh phản hồi (chênh lệch 0) |
| T15 | Gửi khảo sát lần 2 cho cùng `CareID` | PASS | Mã 50037 |
| T16 | Gửi khảo sát cho việc của khách khác | PASS | Mã 50036 |
| T17 | `sp_EscalateOverdueFeedback` chạy 2 lần | PASS | Có dòng cấp 2; chạy lại không tăng cấp |
| T18 | Phản hồi mới không nhập hạn | PASS | `DueDate` tự điền (`CreatedTime + 10 giờ` với Priority 1); `FirstResponseTime` được điền |
| T19 | `FEEDBACK_HISTORY` | PASS | Chạy lại bằng tài khoản nhân viên: `john` (EmployeeID 1) POST `/feedbacks/2/status` → 302; `FEEDBACK_HISTORY` có dòng `InProgress → Resolved`, `ChangedByEmployeeID = 1`, ghi chú `Da xu ly xong, khach xac nhan`. Dòng do `sqlcmd` để NULL là đúng vì không có `SESSION_CONTEXT` |
| T20 | `sp_CareKpiReport`, `sp_CareDashboard` + tab KPI | PASS | `/reports/care-kpi` 200, CSV 200 sau khi sửa B03.1; năm không có dữ liệu trả đủ 12 tháng với 0/— |
| T21 | `sp_DashboardSummary` trên app | PASS | Dashboard `/` 200; 13 cột như đã kiểm ở Bước 1 |
| T22 | `vw_CareSchedule` sau khi app ghi chăm sóc | PASS | Việc mới (10/12, 18/12) xuất hiện ở tab Lịch |
| T23 | `/care` 3 tab với `david` (Support) | PASS | Ba tab 200; nhật ký chỉ đọc việc `Done` (lọc trong `SearchLog`) |
| T24 | `/care` với tài khoản Sales | PASS | `mary` mở `/care/create` → chuyển `/access-denied` (302) |
| T25 | `/care/insights` | PASS | 200; hai bảng khớp `vw_*`. Chạy lại sau khi đổi công thức: 10/10 khách hiện đủ, khách 1 = 46 (CSAT 2 + 3 phản hồi treo + hợp đồng còn 11 ngày), khách 9 ra khỏi danh sách bỏ quên nhờ liên lạc `Outbound` 26/09; nhãn "Liên lạc gần nhất" hiển thị đúng VI |
| T26 | `/customers/{id}` tab người đầu mối | PASS | 200; thêm người đầu mối 302 và có dòng; thiếu email/phone bị chặn kèm thông báo |
| T27 | Người đầu mối của khách khác gắn vào việc | PASS | Mã **50035** (`sp_AddCareTask` dùng 50035; kế hoạch ghi 50039 — 50039 là mã của trigger cho liên kết khác, cả hai đều có thông điệp) |
| T28 | `/portal/surveys` (`abc`) | PASS | GET 200; gửi CSAT 2 + NPS 6 → 302, `vw_PendingSurvey` còn 0, sinh phản hồi ưu tiên 1 kênh Survey |
| T29 | `/portal/care` | PASS | 200; `GetCaresAsync` chỉ trả việc `Done`, không có việc `Planned` |
| T30 | Chuông nhân viên + chuông khách | PASS | Tạo việc quá hạn thật: dời `CARE 21` (người phụ trách `john`) về `02/12/2026` → `vw_CareAlerts` có dòng `CareOverdue`. Chuông trang `/` hiện nhóm "Việc chăm sóc quá hạn" count **1**, item "Quá hạn từ 02/12/2026" trỏ `/care/21`, bấm vào mở 200. Đã trả `ScheduledDate` về `08/12/2026`. Chuông khách (`vw_PendingSurvey`) đã kiểm ở T28 |
| T31 | Job khởi động | PASS | Log có `EXEC dbo.sp_RunCareJobs` lúc app lên; lỗi job không làm app dừng |
| T32 | XSS + tiếng Việt có dấu + CSV | PASS | Nội dung `<script>alert(1)</script>` hiện dạng `&lt;script&gt;`; trang tiếng Việt đúng; CSV tải 200 |
| T33 | Hồi quy M01–M12 | PASS | `/`, `/contracts`, `/feedbacks`, `/service-requests`, `/inbox`, `/reports/revenue`, `/reports/care`, `/customers` (200); portal `/`, `/portal/chat`, `/portal/contracts`, `/portal/feedbacks`, `/portal/requests` (200) |

## Việc còn lại

- Không còn ca PARTIAL. T19 và T30 đã chạy lại và chuyển PASS (bằng chứng ghi ở bảng trên).
- `dotnet test`: **PASS** - 222/222 (bao gồm `LocalizationTests` bắt thiếu key; lần chạy đầu thiếu
  `Reports_Tab_CareKpi` và `Reports_Kpi_Export` đã bổ sung, chạy lại 0 lỗi).

## Ghi chú môi trường

- File `07_CareEnhancement.sql` đã áp lên `CustomerCareDB` (dev) trong vòng này, sau khi `/care` đã
  chuyển sang gọi thủ tục, nên không còn nguy cơ mất lịch hẹn cũ.
- `CustomerCareDB_Test` được dựng lại đủ 01→07 (bản sao đổi tên DB) khi chạy lại T25, nên có đúng
  công thức điểm mới; `vw_CustomerHealth` và `vw_NeglectedCustomers` cũng đã `CREATE OR ALTER` trên dev.
- Dữ liệu thử trên dev: Care 22 hoàn tất (sinh Care 30), Care 20 dời lịch, Care 19 huỷ, Care 31 và 32
  tạo mới, một người đầu mối cho khách 1, khảo sát cho Care 9 (CSAT 2, NPS 6).
