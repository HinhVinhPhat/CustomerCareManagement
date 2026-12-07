# M17 - Kế hoạch triển khai

Thứ tự: hằng số + bộ đọc CSV → service → controller → view/JS → resource → test. Mỗi bước build được.

## Bước 1 - Hằng số và bộ đọc CSV

1. `Helpers/WorkConstants.cs`, lớp `Customers`: `BulkMax = 100`, `ImportMaxRows = 500`,
   `ImportMaxBytes = 2 * 1024 * 1024`, danh sách `BulkActions` (`Assign`, `Deactivate`, `Activate`).
2. `Helpers/CustomerCsv.cs`:
   - `Read(string text)` trả `IReadOnlyList<CustomerCsvRow>`; mỗi dòng có `LineNumber` và các cột
     dạng chuỗi.
   - Tự tách ô theo RFC4180 (nháy kép, `""`, CRLF/LF), bỏ BOM, đọc tiêu đề không phân biệt hoa thường.
   - Thiếu cột `CustomerName` → `BusinessException("Validation_ImportHeader")`.
   - `Template()` trả nội dung CSV mẫu dùng `CsvWriter.Build`.
3. Giới hạn số dòng/byte kiểm ở controller trước khi đọc.

## Bước 2 - ViewModel

`Models/ViewModels/CustomerBulkViewModels.cs`:
- `CustomerBulkResult(int Affected)`.
- `CustomerImportRow` (dòng đã đọc, chuỗi thô).
- `CustomerImportError(int LineNumber, string? CustomerName, string ErrorKey)`.
- `CustomerImportResult(int Imported, IReadOnlyList<CustomerImportError> Errors)` +
  `HasErrors`.
- `CustomerImportViewModel` (Owners, OwnerEmployeeId, ErrorKey, Result).

## Bước 3 - Service

`ICustomerService` thêm:
- `Task<int> BulkAsync(string action, IReadOnlyList<int> ids, int? ownerId, CancellationToken)`.
- `Task<CustomerImportResult> ImportAsync(IReadOnlyList<CustomerImportRow> rows, int? defaultOwnerId, CancellationToken)`.

`CustomerService`:
- `BulkAsync`: lọc id > 0, `Distinct`, cắt theo `BulkMax`; kiểm action/owner; mở transaction; đổi chủ
  bằng một lần `SaveChanges` (EF đã tắt OUTPUT cho CUSTOMER) hoặc gọi `sp_SetCustomerStatus` từng id;
  rollback khi lỗi; trả số dòng thực sự đổi.
- `ImportAsync`:
  - nạp trước owner theo `ACCOUNT.Username` và email đã có;
  - mỗi dòng dựng `CustomerFormViewModel`, chạy `Validator` + `Validate()` của form;
  - map loại/giới tính/ngày sinh; kiểm email trùng trong tệp và CSDL; tra owner;
  - dòng hợp lệ dựng `Customer` qua `Apply`, thêm một lần; lỗi CSDL dịch sang resource key chung;
  - trả kết quả gồm số đã thêm và danh sách lỗi theo dòng.

## Bước 4 - Controller

`CustomersController`:
- `POST /customers/bulk` `[Authorize(Manager,Sales)]`, nhận `int[] ids, string? action, int? ownerId`.
  Thành công: `TempData` message + redirect về `/customers` kèm query hiện tại (hidden `returnUrl`).
- `GET /customers/import` và `POST /customers/import` (`IFormFile file, int? ownerId`).
- `GET /customers/import/template`: trả `File(CsvWriter.ToUtf8WithBom(...), "text/csv", "mau-khach-hang.csv")`.
- Kiểm kích thước/đuôi tệp; đọc UTF-8; gọi `CustomerCsv.Read`; bắt `BusinessException` để hiện lỗi.

## Bước 5 - View + JS

1. `Views/Customers/Index.cshtml`: bọc bảng trong `<form id="bulkForm">`, thêm `_BulkBar`.
2. `_BulkBar.cshtml`: chọn hành động, dropdown owner, nút Áp dụng, số đã chọn; `data-confirm` cho
   ngừng/chăm sóc lại.
3. `_CustomerTable.cshtml` + `_CustomerRow.cshtml`: cột checkbox khi được sửa; checkbox "chọn cả trang".
4. `wwwroot/js/site.js`: đếm checkbox, bật/tắt nút, hiện/ẩn owner, chọn cả trang; khi hành động nguy
   hiểm thì đặt `data-confirm-*` trước khi submit (dùng dialog sẵn có).
5. `Views/Customers/Import.cshtml` + `_ImportForm.cshtml` + `_ImportResult.cshtml`.

## Bước 6 - Resource VI/EN

Thêm cùng thứ tự ở hai tệp:
`Customer_Bulk`, `Customer_BulkSelected`, `Customer_BulkAction`, `Customer_BulkAssign`,
`Customer_BulkDeactivate`, `Customer_BulkActivate`, `Customer_BulkOwner`, `Customer_BulkApply`,
`Customer_BulkDone`, `Customer_BulkDeactivateTitle/Body`, `Customer_BulkActivateTitle/Body`,
`Customer_BulkNothing`, `Customer_Import`, `Customer_ImportTitle`, `Customer_ImportIntro`,
`Customer_ImportFile`, `Customer_ImportOwner`, `Customer_ImportSubmit`, `Customer_ImportTemplate`,
`Customer_ImportHint`, `Customer_ImportDone`, `Customer_ImportSummary`, `Customer_ImportErrors`,
`Customer_ImportLine`, `Customer_ImportName`, `Customer_ImportReason`, `Customer_ImportBack`,
`Validation_ImportHeader`, `Validation_ImportTooLarge`, `Validation_ImportTooManyRows`,
`Validation_ImportFileType`, `Error_ImportOwnerUnknown`, `Error_ImportDuplicateEmail`,
`Error_ImportDateInvalid`.

## Bước 7 - Test

1. `CustomerCsvTests.cs` (thuần): ô có dấu phẩy/nháy kép/xuống dòng, BOM, thiếu tiêu đề, dòng thiếu
   cột, tệp mẫu đọc lại được.
2. `CustomerBulkDatabaseTests.cs` (SQL Server thật):
   - đổi chủ 2 khách trong transaction;
   - ngừng rồi chăm sóc lại;
   - id rỗng/không tồn tại trả lỗi;
   - import 2 dòng hợp lệ + 1 email trùng → thêm 2, lỗi đúng dòng;
   - import ngày sinh sai định dạng → lỗi dòng, không thêm.
   Mỗi test dùng email có tiền tố riêng để không đụng nhau.
3. Kiểm tay: chọn nhiều dòng, đổi chủ, ngừng/chăm sóc lại, Support bị chặn, import tệp mẫu, EN/VI.
4. Ghi `test-results.md`, `bug-report.md`, `report.md`.
