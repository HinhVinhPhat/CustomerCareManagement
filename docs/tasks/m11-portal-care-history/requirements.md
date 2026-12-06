# M11 - Tab "Chăm sóc" trong portal khách (hướng A)

Trạng thái: **đã duyệt hướng A** (chủ dự án chọn "làm thêm hướng A", 2026-12-01; cột hiển thị chốt
"Loại + ngày + nhân viên + lịch hẹn").

## 0. Bối cảnh

M10 bàn giao xong nhưng lộ một khoảng trống: bảng `CARE` là nhật ký chăm sóc nội bộ, portal khách
(`PortalNavigation.cs`) không có mục nào đọc `CARE`, nên khách không biết mình đã được chăm sóc gì
và lần hẹn kế tiếp là khi nào. Đây là chân "self-service" của một hệ thống CSKH.

## 1. Phạm vi

- Thêm tab **"Chăm sóc"** `/portal/care` vào sidebar portal (giữa "Yêu cầu dịch vụ" và "Phản hồi").
- Trang chỉ đọc, liệt kê các lần chăm sóc của chính khách đang đăng nhập (`CARE.CustomerID` = claim):
  - Ngày chăm sóc
  - Loại chăm sóc (nhãn từ danh mục động, `L.LabelOrCode("CareType", ...)`)
  - Nhân viên chăm sóc (`EMPLOYEE.FullName`)
  - Lịch hẹn kế tiếp (hoặc "Chưa có lịch hẹn")
- **Không hiển thị** `CARE.Content` và `CARE.Result` (ghi chú/kết quả nội bộ của nhân viên).
- Sắp xếp mới nhất trước; rỗng thì hiện câu "Bạn chưa có lần chăm sóc nào."
- Trang lỗi đọc dữ liệu: khối lỗi chung `_BlockError`, không hiện bảng rỗng giả.

## 2. Quy tắc

1. Không đổi CSDL, không chạy lại file SQL.
2. Mọi truy vấn lọc theo `customerID` lấy từ claim (`User.GetCustomerID()`), không nhận từ URL.
3. Chỉ đọc — không có form, không POST, không nút hành động.
4. Mọi chữ qua resource key, VI + EN cùng lúc.
5. Ngày theo `Utils.FormatDate` (dd/MM/yyyy).

## 3. Tiêu chí nghiệm thu

- [ ] Sidebar portal có mục "Chăm sóc", đứng đúng vị trí, chỉ khách đăng nhập thấy.
- [ ] `abc` mở `/portal/care` thấy 4 lần chăm sóc (01/02, 02/08, 21/10, 25/11/2026) kèm nhân viên
      và lịch hẹn kế tiếp (25/11 -> 02/12/2026).
- [ ] `emily` chỉ thấy lần chăm sóc của mình (03/07/2026, loại Birthday).
- [ ] Không có `Content`/`Result` trong HTML.
- [ ] Khách có 0 lần chăm sóc thấy câu rỗng, không thấy bảng trống.
- [ ] Nhân viên mở `/portal/care` bị chặn (chỉ `Roles = Customer`).
- [ ] `dotnet build` 0 lỗi; `dotnet test` 222/222; key mới đủ VI + EN.

## 4. Không làm

- Chuông nhóm "lịch hẹn sắp tới" (hướng B) — chưa được chọn.
- Hiện nội dung/kết quả chăm sóc, CSAT trong portal — cần bàn riêng.
