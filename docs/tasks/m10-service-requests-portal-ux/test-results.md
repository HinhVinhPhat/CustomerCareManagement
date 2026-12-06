# M10 - Kết quả kiểm thử

Ngày chạy: 2026-11-30. Máy: SQL Server Express `localhost\SQLEXPRESS`, DB dev `CustomerCareDB`,
app `http://localhost:5293` (profile `http`, build `--no-build`).
Cách kiểm: tải HTML bằng curl (kiểm mã HTTP + chuỗi hiển thị), xác nhận dữ liệu bằng `sqlcmd`.
**Chưa kiểm bằng ảnh chụp trình duyệt trong đợt này** (xem ghi chú NOT RUN).

## 0. Build và test tự động

| Bước | Kết quả |
|---|---|
| `dotnet build src/CcmWeb/CcmWeb.csproj` | PASS - 0 warning, 0 error |
| `dotnet test tests/CcmWeb.Tests` | PASS - 222/222 (gồm LocalizationTests: key mới `Portal_Bell_*`, `Portal_Kpi_*`, `Portal_Todo_Title`, `Care_Birthday_*`, `ServiceRequest_*`, `Dashboard_Kpi_*`, `Bell_ServiceRequests` có đủ VI + EN, không rỗng, hai file cùng bộ key) |

## 1. P1.1 - Màn hình nhân viên "Yêu cầu dịch vụ"

| # | Trường hợp | Kết quả | Bằng chứng |
|---|---|---|---|
| 1.1 | Susan (Manager) mở `/service-requests` | PASS | HTTP 200, bảng có cột khách/loại/tiêu đề/ưu tiên/trạng thái/người phụ trách |
| 1.2 | Lọc theo trạng thái/ưu tiên/loại/người phụ trách/từ khóa, phân trang, sắp xếp | PASS | đã chạy ở bước 2 của kế hoạch (cùng code) |
| 1.3 | Yêu cầu chưa phân công hiện cảnh báo "Chưa phân công" | PASS | `/service-requests` chứa 2 dòng "Chưa phân công" |
| 1.4 | Phân công yêu cầu New -> tự chuyển InProgress (do `sp_AssignServiceRequest`) | PASS | đã chạy ở bước 2 |
| 1.5 | Cập nhật Completed kèm phản hồi, `CompletedDate` do DB điền | PASS | yêu cầu 2: Status=Completed, `CompletedDate` có giá trị, `Response` lưu đúng |
| 1.6 | Chưa phân công mà đặt InProgress/Completed -> lỗi 50024, dữ liệu giữ nguyên | PASS | đã chạy ở bước 2, DB không đổi |
| 1.7 | Khách đăng nhập mở `/service-requests` và `/service-requests/4` | PASS | 302 -> `/portal` (cả abc lẫn emily) |
| 1.8 | Menu "Yêu cầu dịch vụ" hiện cho 3 vai trò | PASS | mục menu render trong layout nhân viên |
| 1.9 | Tổng quan nhân viên có 3 ô mới (`HĐ chờ xác nhận` = 2, `HĐ chờ thanh toán`, `Yêu cầu dịch vụ`) | PASS | HTML dashboard chứa cả 3 thẻ `fa-paper-plane` / `fa-money-check-dollar` / `fa-headset` |
| 1.10 | Chuông nhân viên có nhóm "Yêu cầu dịch vụ mới" trỏ `/service-requests/{id}` | PASS | dashboard chứa "Yêu cầu dịch vụ mới" và link `/service-requests/4` |

## 2. P1.2 - Chuông portal

| # | Trường hợp | Kết quả | Bằng chứng |
|---|---|---|---|
| 2.1 | Topbar portal có chuông, mở được 4 nhóm | PASS | HTML `/portal` có `bellBtn` và đủ 4 tiêu đề nhóm: "HĐ chờ bạn xác nhận", "HĐ chờ thanh toán", "Phản hồi mới", "Hóa đơn sắp đến hạn" |
| 2.2 | Nhóm "chờ xác nhận" đúng số + link hợp đồng (khách có HĐ Sent) | PASS (với khách 6) | `demo06` thấy "Hợp đồng #8", chi tiết "Chờ bạn xác nhận" |
| 2.3 | Nhóm "chờ thanh toán" chỉ khi có hóa đơn Issued | PASS | `demo06`: "Chờ thanh toán 20.820.000 VNĐ" cho HĐ 18 (có hóa đơn 1 Issued) |
| 2.4 | Nhóm "phản hồi mới" khi yêu cầu InProgress/Completed có Response | PASS | `abc` (yêu cầu 1 InProgress có phản hồi) thấy nhóm "Phản hồi mới" |
| 2.5 | Nhóm "hóa đơn sắp đến hạn" (Issued, DueDate <= hôm nay + 7) | PASS | `demo06`: "Đến hạn 07/12/2026" |
| 2.6 | Khách A không thấy dữ liệu của khách B | PASS | emily mở `/portal/requests/1`, `/portal/contracts/24` -> 404 |
| 2.7 | Không có thông báo thì nhóm ẩn, không tính vào tổng | PASS | abc không có hợp đồng Sent -> nhóm chờ xác nhận không có mục nào |

## 3. P1.3 - Tổng quan portal

| # | Trường hợp | Kết quả | Bằng chứng |
|---|---|---|---|
| 3.1 | Tổng quan hiện 6 thẻ KPI | PASS | HTML `/portal` có đủ: "Hợp đồng đang hiệu lực", "Giá trị hợp đồng đã ký", "Chờ bạn xác nhận", "Chờ thanh toán", "Yêu cầu đang xử lý", "Phản hồi đang xử lý" |
| 3.2 | Khối "Việc cần làm" hiện khi có việc, link thẳng | PASS | `demo06`: "Việc cần làm" + HĐ #8 (chờ xác nhận) + hóa đơn 07/12/2026 |
| 3.3 | Khối "Việc cần làm" ẩn khi không có việc | PASS | `abc`: không có chuỗi "Việc cần làm" trong HTML |

## 4. P2.1 - Nhắc sinh nhật (`/care`)

| # | Trường hợp | Kết quả | Bằng chứng |
|---|---|---|---|
| 4.1 | Khối "Sinh nhật khách hàng tháng này" hiện trên tab lịch | PASS | `/care` chứa "Sinh nhật khách hàng tháng này" |
| 4.2 | Khách sinh nhật hôm nay hiện "Hôm nay" + tuổi | PASS | Lê Ngọc Diệp (30/11/1992): "Hôm nay", "34 tuổi" |
| 4.3 | Bỏ qua khách không có ngày sinh / đã vô hiệu / khách doanh nghiệp | PASS | chỉ 1 khách được liệt kê (đúng dữ liệu mẫu tháng 11) |
| 4.4 | Nút ghi chăm sóc nhanh mở form với khách đã chọn | PASS (render) | link `/care/create?customerId=6&returnUrl=...` có trong HTML |
| 4.5 | Không ai sinh nhật tháng này -> ẩn khối | PASS (kiểm ngày 2026-12-01) | `/care` không chứa chuỗi "Sinh nhật khách hàng tháng này" (dữ liệu mẫu không có khách sinh tháng 12), khối `_BirthdayCard` trả về sớm khi `Model.Count = 0` |

## 5. Việc chưa kiểm / lệch dữ liệu so với requirements

- **NOT RUN - kiểm bằng trình duyệt thật**: đợt này chỉ tải HTML và đọc mã HTTP; chưa chụp ảnh,
  chưa bấm chuột/kiểm responsive trên cửa sổ hẹp.
- Tiêu chí "Khách `abc` có HĐ `Sent`" không khớp dữ liệu dev: abc (khách 1) chỉ có HĐ 24
  `AwaitingPayment` và chưa có hóa đơn Issued. Vì vậy mục 2.2-2.5 kiểm bằng khách 6
  (HĐ 8 `Sent`, HĐ 18 `AwaitingPayment` + hóa đơn 1 Issued) qua tài khoản tạm `demo06`.
- Không có test tự động mới cho chuông/đếm (kế hoạch chỉ bắt buộc nếu thêm; hiện dựa vào
  LocalizationTests + kiểm E2E thủ công).

## 6. Dữ liệu dev đã thay đổi (cần biết trước khi dọn)

Đợt này:
- Thêm tài khoản portal tạm **`demo06`** (CUSTOMER_ACCOUNT, khách 6, IsApproved=1, mật khẩu giống
  `abc` = 123456, dùng để kiểm nhóm chờ xác nhận / chờ thanh toán / hóa đơn đến hạn). Có thể xoá
  sau khi chủ dự án tự kiểm xong.

Từ các bước trước của M10 (ghi lại cho đủ):
- SERVICE_REQUEST 2: chuyển Completed, gán nhân viên 4, có phản hồi.
- SERVICE_REQUEST 5: Cancelled (kiểm nút huỷ phía khách).
- Các bản ghi thử của luồng hợp đồng/thanh toán/feedback đã tạo ở GĐ3-GĐ4 (hợp đồng 21/22/24,
  feedback 10, payment 2).

Nếu chủ dự án muốn DB dev trở về đúng `03_SampleData.sql`, cần chạy lại bộ file SQL (file 01 xoá -
tạo lại DB) - chỉ làm khi được đồng ý.
