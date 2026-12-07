# M17 - Báo cáo

## 1. Đã làm

- **Hằng số**: `WorkConstants.Customers` gồm `BulkMax = 100`, `ImportMaxRows = 500`,
  `ImportMaxBytes = 2 MB` và `BulkActions` (`Assign`, `Deactivate`, `Activate`).
- **Bộ đọc CSV** `Helpers/CustomerCsv.cs`:
  - `Read(text)` tách ô theo RFC 4180 (nháy kép, `""`, CRLF/LF), bỏ BOM, đọc tiêu đề không phân biệt
    hoa thường; thiếu cột `CustomerName` là lỗi ở mức tệp.
  - Giữ số dòng vật lý để thông báo lỗi khớp với Excel.
  - `Template()` sinh tệp mẫu bằng `CsvWriter`.
- **ViewModel** `Models/ViewModels/CustomerBulkViewModels.cs`: dòng đọc thô, lỗi theo dòng, kết quả
  import, ViewModel trang import.
- **Service** `CustomerService`:
  - `BulkAsync`: lọc/khử trùng id, cắt theo `BulkMax`, kiểm action và owner, mở transaction; đổi chủ
    bằng EF (bảng `CUSTOMER` đã tắt `OUTPUT`), ngừng/chăm sóc lại gọi `sp_SetCustomerStatus` từng id;
    rollback khi lỗi.
  - `ImportAsync`: nạp owner theo `ACCOUNT.Username` và email đã có; mỗi dòng dựng
    `CustomerFormViewModel` và chạy đúng validator của form thêm khách; nhận cả mã tiếng Anh lẫn nhãn
    tiếng Việt cho loại/giới tính; ngày `dd/MM/yyyy` hoặc `yyyy-MM-dd`; dòng hợp lệ thêm một lần, dòng
    lỗi trả về số dòng + resource key.
- **Controller** `CustomersController`:
  - `POST /customers/bulk` (`[Authorize(Manager,Sales)]`) quay lại đúng danh sách qua `returnUrl` nội bộ.
  - `GET/POST /customers/import`, `GET /customers/import/template` (UTF-8 BOM).
  - Chặn tệp rỗng, sai đuôi, quá 2 MB, quá 500 dòng.
- **View + JS**:
  - `Index.cshtml` bọc bảng trong form bulk; `_BulkBar.cshtml`; checkbox ở `_CustomerTable` và
    `_CustomerRow`; nút Import CSV.
  - `Import.cshtml`, `_ImportForm.cshtml`, `_ImportResult.cshtml` (bảng lỗi theo dòng).
  - `site.js`: đếm đã chọn, chọn cả trang, bật/tắt nút, hiện dropdown owner, gắn `data-confirm-dynamic`
    để ngừng/chăm sóc lại dùng `_ConfirmDialog` chung.
  - `_ActionMessage.cshtml` hỗ trợ `TempData["MessageArg"]` cho câu có `{0}`.
- **Resource VI/EN**: toàn bộ key M17 (`Customer_Bulk*`, `Customer_Import*`, `Validation_Import*`,
  `Error_Import*`).
- **Tài liệu**: thêm `requirements.md`, `plan.md`, `test-results.md`, `bug-report.md`, báo cáo này;
  cập nhật `docs/design.md` mục 4 (sitemap) và 6.3 (danh sách khách hàng).

## 2. Kiểm chứng đã chạy

| Lệnh / thao tác | Kết quả |
|---|---|
| `dotnet build src\CcmWeb\CcmWeb.csproj` | 0 lỗi |
| `dotnet test tests\CcmWeb.Tests\CcmWeb.Tests.csproj` | 246/246 PASS |
| Đổi chủ 3 khách, ngừng/chăm sóc lại 2 khách | PASS |
| Áp dụng khi chưa chọn khách | PASS (alert, không đổi dữ liệu) |
| Import 2 hợp lệ + 1 email trùng | PASS (thêm 2, lỗi dòng 4) |
| Import toàn hợp lệ | PASS (chuyển trang + toast) |
| Import thiếu tiêu đề / quá 500 dòng | PASS (alert, không ghi) |
| Tải tệp mẫu | PASS (UTF-8 BOM, 385 byte) |
| Support bị chặn bulk/import | PASS (chuyển `/access-denied`) |
| Chuyển EN/VI | PASS |

## 3. Chưa chạy / cần làm tiếp

- Bấm tay trên trình duyệt thật cho phần JavaScript của thanh bulk (đếm, chọn cả trang, hộp xác
  nhận) — hiện mới kiểm qua HTML/HTTP và đọc mã.
- Đo hiệu năng với tệp đúng 500 dòng đủ cột.

## 4. Bước chờ duyệt

- Người dùng xem lại M17 và đồng ý cho commit/push; sau đó chuyển sang **M18 - SLA theo giờ làm việc**.
