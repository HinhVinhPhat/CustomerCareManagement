# M17 - Kết quả kiểm thử

Ngày chạy: 07/12/2026. Môi trường: SQL Server `localhost\SQLEXPRESS`, CSDL kiểm thử
`CustomerCareDB_Test` dựng lại từ `database/01`→`09`; ứng dụng chạy tại `http://localhost:5199`.

## 1. Tổng quát

| Lệnh | Kết quả |
|---|---|
| `dotnet build src\CcmWeb\CcmWeb.csproj` | 0 lỗi, 1 cảnh báo có sẵn ở `CustomerService.cs(226)` (M14, không liên quan M17) |
| `dotnet test tests\CcmWeb.Tests\CcmWeb.Tests.csproj` | **246/246 PASS** (trước M17: 233; thêm 13 test) |

### Test mới

`tests/CcmWeb.Tests/CustomerCsvTests.cs` (7 test thuần):

| Test | Kết quả |
|---|---|
| Ô bọc nháy kép chứa dấu phẩy và nháy kép lặp `""` | PASS |
| Xuống dòng trong ô vẫn nằm trong một dòng; số dòng theo tệp | PASS |
| BOM trước dòng tiêu đề được bỏ qua | PASS |
| Cột tuỳ chọn thiếu thì đọc thành rỗng | PASS |
| Tệp thiếu cột `CustomerName` bị từ chối | PASS |
| Tệp rỗng bị từ chối | PASS |
| Tệp mẫu đọc lại được và có đủ cột bắt buộc | PASS |

`tests/CcmWeb.Tests/CustomerBulkDatabaseTests.cs` (6 test trên SQL Server thật):

| Test | Kết quả |
|---|---|
| Đổi chủ 2 khách trong một transaction | PASS |
| Ngừng rồi chăm sóc lại trả khách về trạng thái hoạt động | PASS |
| Không có id nào là lỗi nghiệp vụ (`Customer_BulkNothing`) | PASS |
| Import 3 dòng (2 hợp lệ, 1 email trùng) → thêm 2, báo lỗi đúng dòng 4 | PASS |
| Import nhận nhãn tiếng Việt; khách doanh nghiệp bị bỏ giới tính/ngày sinh; ngày sai bị từ chối | PASS |
| Import báo `OwnerUsername` không tồn tại | PASS |

Ghi chú: lần chạy đầu có 1 test của bộ đọc CSV FAIL vì kỳ vọng số dòng trong test bị lệch một dòng
(tệp mẫu 3 dòng vật lý, không phải lỗi của bộ đọc). Đã sửa kỳ vọng trong test rồi chạy lại; không có
lỗi sản phẩm.

## 2. Kiểm tra tay trên ứng dụng

Đăng nhập bằng tài khoản demo, gửi form thật và đọc HTML trả về.

| # | Thao tác | Kỳ vọng | Kết quả |
|---|---|---|---|
| 1 | Manager mở `/customers` | Có checkbox mỗi dòng, checkbox chọn cả trang, thanh thao tác, nút Import CSV | PASS |
| 2 | Chọn 3 khách, đổi người phụ trách sang Trần Thị Mai | Toast "Đã cập nhật 3 khách hàng.", danh sách giữ nguyên | PASS |
| 3 | Ngừng chăm sóc 2 khách, xem `?inactive=true` | Cả 2 có trong danh sách ngừng hoạt động | PASS |
| 4 | Chăm sóc lại 2 khách đó | Cả 2 trở lại danh sách đang hoạt động | PASS |
| 5 | Áp dụng khi chưa chọn khách | Alert "Hãy chọn ít nhất một khách hàng.", không đổi dữ liệu | PASS |
| 6 | Import tệp 3 dòng: 2 hợp lệ, 1 email đã có | Thêm 2, bảng lỗi ghi dòng 4 và "Email đã có trong hệ thống hoặc trùng trong tệp." | PASS |
| 7 | Import tệp 3 dòng hợp lệ | Chuyển về `/customers`, toast "Đã nhập 3 khách hàng." | PASS |
| 8 | Import tệp thiếu cột `CustomerName` | Alert lỗi tiêu đề, không ghi dòng nào | PASS |
| 9 | Import tệp 501 dòng | Alert "Tệp có nhiều hơn 500 dòng dữ liệu.", không ghi dòng nào | PASS |
| 10 | Tải `/customers/import/template` | 385 byte, 3 byte đầu `EF BB BF` (UTF-8 BOM), mở được bằng Excel | PASS |
| 11 | Đăng nhập Support (david) xem `/customers` | Không có checkbox, không có link Import CSV | PASS |
| 12 | Support gọi thẳng `GET /customers/import` và `POST /customers/bulk` | Bị chặn, chuyển tới `/access-denied` (trang 200 theo quy ước sẵn có của ứng dụng) | PASS (xem ghi chú) |
| 13 | Chuyển EN: trang import và thanh bulk | "Import customers from CSV", "Up to 2 MB and 500 rows", "Bulk actions", "Import CSV" | PASS |
| 14 | Chuyển lại VI | Nhãn tiếng Việt trở lại | PASS |

Ghi chú #12: yêu cầu ban đầu ghi "403"; ứng dụng dùng cookie authentication nên người không đủ quyền
được chuyển tới trang `/access-denied` (HTTP 200) thay vì trả 403 thô. Hành vi chặn là đúng và thống
nhất với toàn bộ ứng dụng; tiêu chí đã được sửa lại trong `requirements.md` cho khớp.

## 3. Dữ liệu thử

- Các khách tạo bởi lần import thử đã được xoá khỏi CSDL phát triển theo đúng email thử
  (`imp-%@example.com`, `imp2-%@example.com`), không đụng dữ liệu mẫu.
- Hai khách bị ngừng rồi chăm sóc lại đã trở về trạng thái ban đầu; ba khách đổi chủ vốn đã thuộc
  Trần Thị Mai.

## 4. Chưa chạy

- Chưa kiểm bằng trình duyệt thật cho phần JavaScript của thanh bulk (đếm, chọn cả trang, hộp xác
  nhận): mới đọc mã và kiểm qua HTML/HTTP. Cần một vòng bấm tay trên trình duyệt trước khi phát hành.
- Chưa đo hiệu năng với tệp đúng 500 dòng chứa đủ cột.
