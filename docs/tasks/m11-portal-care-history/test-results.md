# M11 - Kết quả kiểm thử

Ngày chạy: 2026-12-01. SQL Server Express `localhost\SQLEXPRESS`, DB dev `CustomerCareDB`,
app `http://localhost:5293` (build mới, `--no-build`).
Cách kiểm: curl (mã HTTP + chuỗi trong HTML) + đối chiếu `sqlcmd`. Chưa chụp ảnh trình duyệt.

## 0. Build / test

| Bước | Kết quả |
|---|---|
| `dotnet build src/CcmWeb/CcmWeb.csproj` | PASS - 0 warning, 0 error |
| `dotnet test tests/CcmWeb.Tests` | PASS - 222/222 (LocalizationTests: `Portal_Nav_Care`, `Portal_Care_*`, `Portal_NoCares` có đủ VI + EN, không rỗng) |

## 1. Tiêu chí nghiệm thu

| # | Trường hợp | Kết quả | Bằng chứng |
|---|---|---|---|
| 1 | Sidebar portal có mục "Chăm sóc" trỏ `/portal/care` | PASS | HTML `/portal/care` có link `/portal/care` (active) và nhãn "Chăm sóc" |
| 2 | `abc` thấy 4 lần chăm sóc của mình | PASS | Ngày 03/02, 02/08, 21/10, 25/11/2026; nhân viên "Lê Minh Đức" x3, "Phạm Thu Hà" x1 |
| 3 | Lịch hẹn kế tiếp hiện đúng, lần không có hẹn hiện "Chưa có lịch hẹn" | PASS | 05/03, 22/08, 02/12/2026 + 1 dòng "Chưa có lịch hẹn" |
| 4 | `emily` chỉ thấy lần chăm sóc của mình | PASS | 03/07/2026, loại "Sinh nhật", "Phạm Thu Hà" — không lẫn dòng của abc |
| 5 | Không lộ `Content`/`Result` nội bộ | PASS | grep các chuỗi thật trong DB ("Khách hứa phản hồi", "Rất hài lòng", "hợp đồng ERP sắp hết hạn"...) = 0 kết quả |
| 6 | Khách chưa có lần chăm sóc: câu rỗng, không bảng trống | PASS | `demo06` (khách 6): 200, có "Bạn chưa có lần chăm sóc nào.", không có `<tbody>` |
| 7 | Nhân viên mở `/portal/care` bị chặn | PASS | susan: 302 -> `/access-denied?ReturnUrl=%2Fportal%2Fcare` |

## 2. Chưa kiểm

- NOT RUN: kiểm bằng trình duyệt thật / responsive (chỉ đọc HTML).
- EN của trang: chỉ được LocalizationTests đảm bảo key tồn tại; chưa bật EN để xem câu chữ.

## 3. Dữ liệu dev

Không thay đổi dữ liệu mới. Tài khoản tạm `demo06` (tạo ở M10) vẫn còn, dùng để kiểm trạng thái
rỗng và chuông; có thể xoá khi anh kiểm xong.
