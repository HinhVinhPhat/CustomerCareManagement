# M16 - Kết quả kiểm thử

Ngày chạy: 07/12/2026. Môi trường: SQL Server `localhost\SQLEXPRESS`, CSDL kiểm thử
`CustomerCareDB_Test` dựng lại từ `database/01`→`09`; ứng dụng chạy tại `http://localhost:5199`.

## 1. Tự động

| Lệnh | Kết quả |
|---|---|
| `dotnet build src\CcmWeb\CcmWeb.csproj` | 0 lỗi, 1 cảnh báo có sẵn ở `CustomerService.cs` |
| `dotnet test tests\CcmWeb.Tests\CcmWeb.Tests.csproj` | **233/233 PASS** (trước M16: 227; thêm 6 test) |

### Test mới

`tests/CcmWeb.Tests/SearchDatabaseTests.cs` (6 test, chạy trên SQL Server thật):

| Test | Kết quả |
|---|---|
| Từ khoá khớp trả đủ 4 nhóm cho Manager | PASS |
| Support không nhận dòng `Contract` | PASS |
| Sales nhận `Contract` | PASS |
| `@Take` cắt số dòng mỗi nhóm, `TotalRows` vẫn là tổng thật | PASS |
| Từ khoá 1 ký tự trả 0 dòng | PASS |
| Việc chăm sóc gồm cả `Planned` lẫn `Done` | PASS |
| Service chặn từ khoá ngắn trước khi mở kết nối | PASS |

`tests/CcmWeb.Tests/SearchRulesTests.cs` (4 test thuần):

| Test | Kết quả |
|---|---|
| Bốn tên nhóm khớp `Section` của thủ tục | PASS |
| `MinKeywordLength = 2`, `PerSectionRows = 5` | PASS |
| `CareFilter` nhận `status=All` của link tìm kiếm | PASS |
| Bộ lọc care mặc định không thêm `status=` | PASS |

## 2. Kiểm tra tay trên ứng dụng

Đăng nhập bằng tài khoản demo, gọi trang và đọc HTML trả về.

| # | Thao tác | Kỳ vọng | Kết quả |
|---|---|---|---|
| T01 | `john` mở `/search?q=ABC` (VI) | 4 nhóm Khách hàng/Hợp đồng/Phản hồi/Việc chăm sóc, dòng tổng kết | PASS |
| T02 | Như T01, đổi sang EN | Customers / Contracts / Feedback / Care tasks, "View all" | PASS |
| T03 | Ô tìm trên topbar | `action="/search"`, giữ `value="ABC"`, có `data-all-url` | PASS |
| T04 | Nhóm Hợp đồng có 6 kết quả | Có link "Xem tất cả" tới `/contracts?q=ABC` | PASS |
| T05 | Nhóm Việc chăm sóc có 8 kết quả | Link tới `/care?tab=log&q=ABC&status=All` | PASS |
| T06 | `david` (Support) mở `/search?q=ABC` | 3 nhóm, không có biểu tượng/nhóm Hợp đồng, không link `/contracts` | PASS |
| T07 | `mary` (Sales) mở `/search?q=ABC` | Có nhóm Hợp đồng và link `/contracts?q=ABC` | PASS |
| T08 | `q=A` | "Hãy nhập ít nhất 2 ký tự", không gọi CSDL | PASS |
| T09 | `q=ZZZZZZ` | "Không tìm thấy kết quả nào cho ..." kèm từ khoá | PASS |
| T10 | `/search` không có `q` | "Nhập từ khoá để tìm kiếm" | PASS |
| T11 | `/care?tab=log&q=ABC&status=All` | Trang 200, có ô chọn trạng thái | PASS |

Ghi chú: kiểm tra trên dữ liệu dev hiện tại (`ABC` → Hợp đồng 6, Phản hồi 4, Việc chăm sóc 8). Trên
CSDL kiểm thử dựng từ mẫu, số lượng nhỏ hơn nhưng cùng quy tắc.

## 3. Chưa chạy

- Chưa bấm thử bằng trình duyệt thật (dropdown gợi ý, phím Enter); mới kiểm qua HTML máy chủ trả về.
  Phần `site.js` thay đổi nhỏ, đã đọc lại và build không lỗi.
- Chưa chạy trên Docker.
