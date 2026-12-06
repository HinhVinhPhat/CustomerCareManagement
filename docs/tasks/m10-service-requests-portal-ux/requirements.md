# M10 - Yêu cầu dịch vụ cho nhân viên, chuông + tổng quan portal, tính năng chăm sóc bổ sung

Trạng thái: **đã duyệt phạm vi P1 + P2** (chủ dự án chọn "P1 + P2", 2026-11-30). Kết quả kiểm thử
trong `test-results.md`.
Ngày soạn: 2026-11-30. Người duyệt: chủ dự án.

## 0. Bối cảnh và lý do

Đề tài là **Quản lý chăm sóc khách hàng**. Trục chính (liên hệ - chăm sóc - phản hồi - báo cáo)
đã có từ M02-M06. Hai chỗ hở so với đề tài:

1. Portal khách cho phép gửi yêu cầu dịch vụ (`SERVICE_REQUEST`) nhưng **nhân viên chưa có màn hình
   xử lý** - khách gửi xong không ai nhận. Đây là phần "customer service" đúng đề tài nhất mà lại thiếu.
2. Portal khách thiếu **chuông thông báo** (nhân viên có từ M05) và trang Tổng quan của cả hai bên
   thiếu các ô đếm mới phát sinh sau GĐ3/GĐ4: hợp đồng chờ khách xác nhận, hợp đồng chờ thanh toán.

Ngoài ra rà soát tính năng chuẩn của một hệ thống CSKH (mục 5) để chọn thêm phần làm được **không
đổi lược đồ CSDL**.

## 1. Phạm vi

### P1 - bắt buộc (đúng đề tài, chặn demo)

**P1.1. Màn hình "Yêu cầu dịch vụ" cho nhân viên**

- Danh sách `/service-requests`: đọc `vw_ServiceRequestInfo`; lọc theo trạng thái, loại dịch vụ,
  mức ưu tiên, người phụ trách, từ khóa tiêu đề/khách; phân trang như các danh sách khác.
- Chi tiết `/service-requests/{id}`:
  - Thông tin yêu cầu: khách (link hồ sơ), hợp đồng liên quan (link nếu có), loại dịch vụ,
    ưu tiên, tiêu đề, nội dung, thời điểm gửi, người phụ trách hiện tại, phản hồi hiện tại,
    ngày hoàn tất.
  - **Phân công** nhân viên: gọi `sp_AssignServiceRequest`. Khi yêu cầu đang `New`, phân công tự
    chuyển sang `InProgress` (do thủ tục làm, app không tự đổi).
  - **Cập nhật trạng thái + phản hồi** cho khách: gọi `sp_UpdateServiceRequestStatus`
    (New / InProgress / Completed / Cancelled; Completed/Cancelled tự điền ngày hoàn tất trong DB).
  - Lỗi nghiệp vụ dịch sang tiếng Việt: 50023 (không tìm thấy yêu cầu), 50024 (trạng thái không hợp
    lệ / chưa phân công), 50003 (không tìm thấy nhân viên). Không lộ chi tiết SQL.
- Phân quyền: Manager, Sales, Support đều xem và xử lý (GRANT hiện có trong
  `02_Function_View_Proc_Trigger.sql`). Khách đăng nhập bị chặn về `/portal`.
- Menu nhóm "Chăm sóc": thêm mục "Yêu cầu dịch vụ" cho 3 vai trò.
- Thẻ KPI trên tổng quan nhân viên (`/`): thêm ô **"HĐ chờ xác nhận"** (`Sent`) và **"HĐ chờ thanh
  toán"** (`AwaitingPayment`), cùng ô **"Yêu cầu dịch vụ đang mở"** (New + InProgress). Đếm bằng
  truy vấn app trên view có sẵn, **không sửa `sp_DashboardSummary`**.
- Chuông nhân viên: thêm nhóm **"Yêu cầu dịch vụ mới"** (New chưa phân công, ưu tiên High trước).

**P1.2. Chuông thông báo cho portal khách**

- `_PortalTopbar` thêm chuông giống nhân viên (cùng style, dùng chung `site.js` toggle).
- Nguồn thông báo (chỉ dữ liệu của chính khách đang đăng nhập):
  1. **Hợp đồng chờ bạn xác nhận** - `CONTRACT.Status = Sent`.
  2. **Hợp đồng chờ thanh toán** - `Status = AwaitingPayment` và có hóa đơn `Issued`.
  3. **Yêu cầu dịch vụ có phản hồi mới** - `SERVICE_REQUEST.Status IN (InProgress, Completed)
     AND Response IS NOT NULL`.
  4. **Hóa đơn sắp đến hạn** - `Issued`, `DueDate` trong 7 ngày tới.
- Mỗi nhóm: số đếm, tối đa 3 việc, link tới đúng trang portal (`/portal/contracts/{id}`,
  `/portal/requests/{id}`...). Nhóm lỗi thì ẩn, không tính tổng, ghi log (như chuông nhân viên).
- Không có khái niệm "đã đọc": số đếm là việc đang mở, giống chuông nhân viên hiện tại.

**P1.3. Bổ sung ô dữ liệu trang Tổng quan portal**

- Thêm 2 thẻ KPI: **"Chờ bạn xác nhận"** (`Sent`) và **"Chờ thanh toán"** (`AwaitingPayment`),
  có link tới `/portal/contracts`. Lưới 4 thẻ hiện tại thành 6 thẻ (2 hàng trên desktop).
- Thêm khối nhỏ **"Việc cần làm"** trong Tổng quan: danh sách hợp đồng chờ xác nhận + hóa đơn sắp
  đến hạn (tối đa 5 dòng, link thẳng). Không có việc thì ẩn khối (không hiện khối rỗng).

### P2 - bổ sung theo chuẩn CSKH (không đổi lược đồ)

**P2.1. Nhắc sinh nhật khách hàng**
- Trang Chăm sóc `/care`: khối "Sinh nhật trong tháng" (đọc `CUSTOMER.DateOfBirth`, bỏ qua khách
  không có ngày sinh / đã vô hiệu), nút ghi nhanh một lần liên hệ loại phù hợp (dùng form liên hệ sẵn có).
- Đây là hoạt động chăm sóc chủ động (outbound), đúng bản chất `CARE`.

**P2.2. Tổng quan nhân viên: ô "Khách hàng mới 30 ngày" đã có, không thêm trùng.**
Không làm "Việc hôm nay" riêng vì dashboard đã có lịch chăm sóc + phản hồi quá hạn.

### Không làm trong M10 (ghi nhận, cần duyệt riêng)

- **Knowledge base / FAQ** cho portal: cần bảng mới trong `01_CreateTables.sql` và chạy lại CSDL
  (file 01 xoá - tạo lại DB, mất dữ liệu dev) → chỉ làm khi chủ dự án đồng ý đổi lược đồ.
- Omnichannel (email/SMS/Zalo), AI gợi ý trả lời, chiến dịch marketing, SLA tự leo thang theo giờ:
  ngoài phạm vi đồ án.
- Sửa `sp_DashboardSummary`/view/thủ tục hiện có: không cần cho M10.

## 2. Quy tắc nghiệp vụ (bất biến)

1. Không ghi bảng bằng EF cho `SERVICE_REQUEST`: mọi thay đổi qua `sp_AssignServiceRequest` /
   `sp_UpdateServiceRequestStatus` (ngày hoàn tất, ràng buộc "phải phân công trước khi xử lý" do DB giữ).
2. Actor lấy từ claim (`Utils.GetEmployeeID/GetCustomerID`), không lấy từ form.
3. Chuông portal chỉ đọc dữ liệu của `customerID` trong claim; thử mở dữ liệu người khác trả 404.
4. Mọi chữ hiển thị qua resource key, VI mặc định + EN cùng lúc; tiền/ngày theo `Utils`.
5. Thao tác nguy hiểm (Huỷ yêu cầu thay khách) dùng `_ConfirmDialog`; kết quả bằng toast
   `window.ccmToast` / `_ActionMessage`, không dùng `alert()`.
6. Không đổi CSDL, không chạy lại file SQL nào trong M10.

## 3. Tiêu chí nghiệm thu

- [ ] Nhân viên (john / mary / david) mở `/service-requests`, thấy yêu cầu mẫu 1, 2, 3, 10 của
      `03_SampleData.sql`; lọc theo trạng thái/ưu tiên/người phụ trách đúng.
- [ ] Phân công Dịch vụ "Cần tư vấn thêm gói đào tạo" (New) cho một nhân viên → trạng thái tự thành
      InProgress; cập nhật Completed kèm phản hồi → `CompletedDate` được DB điền; khách đăng nhập portal
      thấy phản hồi và chuông báo "có phản hồi mới".
- [ ] Cập nhật InProgress khi chưa phân công → hiện lỗi nghiệp vụ tiếng Việt (50024), dữ liệu giữ nguyên.
- [ ] Khách `abc` có HĐ `Sent` → chuông portal hiện nhóm "chờ xác nhận" đúng số, bấm vào mở đúng HĐ;
      sau khi đồng ý, HĐ chuyển AwaitingPayment → nhóm "chờ thanh toán" xuất hiện.
- [ ] Tổng quan portal hiện 6 thẻ, 2 thẻ mới đúng số; khối "Việc cần làm" ẩn khi không có việc.
- [ ] Tổng quan nhân viên có 3 ô mới; Support thấy đúng (không thấy ô doanh thu như cũ).
- [ ] Khách A không thấy thông báo của khách B; khách mở `/service-requests` bị chuyển `/portal`.
- [ ] `dotnet build` 0 lỗi; `dotnet test` 222/222 + test mới cho chuông/đếm nếu thêm.
- [ ] Mọi key mới có đủ VI + EN, không rỗng.

## 4. Rủi ro

- `sp_AssignServiceRequest` không ghi `CONTRACT_EVENT`/audit riêng: chấp nhận, đúng thiết kế DB hiện tại.
- Trang mới không có trong `docs/design.md` mục 4/5: sẽ bổ sung một dòng vào sitemap/matrix sau khi
  duyệt (sửa tài liệu, không đổi code).
- Chuông portal tính toán 4 nhóm mỗi lần tải trang: dùng truy vấn đếm + TOP 3 nhẹ, cùng cách chuông
  nhân viên đang làm.

## 5. Căn cứ nghiên cứu (tính năng một hệ thống CSKH nên có)

Nguồn: Zendesk "customer service tools 2026", Kayako self-service, HappyFox, Capacity knowledge base.

| Tính năng chuẩn | Trạng thái trong dự án | Quyết định M10 |
|---|---|---|
| Ticketing: chủ sở hữu, ưu tiên, trạng thái, phản hồi | Có `SERVICE_REQUEST` + 2 proc | **P1.1** |
| SLA / quá hạn | Có `FEEDBACK.DueDate` + chuông + dashboard | Giữ nguyên |
| Self-service portal | Có từ M09 | Bổ sung P1.2, P1.3 |
| Thông báo chủ động cho khách | Thiếu | **P1.2** |
| CSAT / khảo sát hài lòng | Có `CARE.SatisfactionScore` + báo cáo | Giữ nguyên |
| Nhắc việc / chăm sóc định kỳ | Có `vw_CareSchedule`; thiếu sinh nhật | **P2.1** |
| Knowledge base / FAQ | Thiếu, cần bảng mới | Đề xuất giai đoạn sau |
| Escalation | Ưu tiên + quá hạn đã có trong chuông | Giữ nguyên |
| Báo cáo | Có `/reports` (doanh thu, chăm sóc) | Giữ nguyên |
