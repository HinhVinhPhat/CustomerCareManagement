# M17 - Thao tác hàng loạt và import khách hàng

## 1. Mục tiêu

Giảm thao tác lặp trên danh sách khách hàng:

1. **Thao tác hàng loạt**: chọn nhiều khách hàng bằng checkbox rồi đổi người phụ trách, ngừng chăm
   sóc hoặc chăm sóc lại trong một lần.
2. **Import CSV**: tải lên một tệp CSV để tạo nhiều khách hàng, kiểm tra từng dòng và báo lỗi rõ
   dòng nào sai, không làm hỏng cả tệp.

Ngoài phạm vi: sửa hàng loạt các trường khác (email, địa chỉ, hạng), xoá khách hàng, nhập từ Excel
`.xlsx`, xuất tệp lỗi để sửa rồi nhập lại.

## 2. Hiện trạng liên quan

- `/customers` đã có bộ lọc, sắp xếp, phân trang; mỗi dòng có nút Xem/Sửa; chỉ Manager và Sales được
  sửa (`CustomersController`, `CustomerService`).
- Đổi trạng thái một khách đi qua `sp_SetCustomerStatus`; không bao giờ xoá khách.
- `CustomerFormViewModel` đã chứa toàn bộ kiểm tra của form thêm/sửa (tên, loại, email/điện thoại,
  ngày sinh, chủ sở hữu, phường/xã).
- `CsvWriter` chỉ để xuất; chưa có bộ đọc CSV.
- Bảng `CUSTOMER` có trigger (hạng, tổng giá trị, audit); EF đã tắt `OUTPUT` cho bảng này.

## 3. Yêu cầu chức năng

### 3.1. Thao tác hàng loạt trên `/customers`

- Chỉ Manager và Sales thấy checkbox và thanh thao tác. Support không thấy, và endpoint POST cũng
  chặn bằng `[Authorize(Roles=...)]`.
- Mỗi dòng có checkbox; tiêu đề bảng có checkbox "chọn cả trang". Chọn/bỏ chọn cập nhật số đã chọn.
- Thanh thao tác gồm:
  - Hành động: **Đổi người phụ trách**, **Ngừng chăm sóc**, **Chăm sóc lại**.
  - Khi chọn "Đổi người phụ trách": hiện dropdown nhân viên.
  - Nút **Áp dụng** bị vô hiệu khi chưa chọn khách hoặc chưa chọn hành động.
- Ngừng chăm sóc / chăm sóc lại hỏi xác nhận bằng `_ConfirmDialog` dùng chung.
- POST `/customers/bulk` với danh sách `ids`, `action`, `ownerId`. Máy chủ kiểm lại:
  - tối đa 100 khách mỗi lần (`WorkConstants.Customers.BulkMax`);
  - `action` thuộc danh sách cho phép;
  - `ownerId` phải là nhân viên có thật khi đổi người phụ trách;
  - bỏ id trùng, bỏ id không tồn tại; nếu không còn id nào hợp lệ thì báo lỗi.
- Đổi người phụ trách ghi `CUSTOMER.OwnerEmployeeID` trong **một transaction**; không ghi cột do
  trigger sở hữu. Ngừng/chăm sóc lại gọi `sp_SetCustomerStatus` cho từng khách trong cùng
  transaction, để một lỗi giữa đường không để lại nửa vời.
- Thành công: quay lại đúng danh sách đang xem (giữ bộ lọc/trang) và hiện toast
  "Đã cập nhật N khách hàng." Lỗi nghiệp vụ: alert đầu trang, giữ nguyên danh sách.

### 3.2. Import CSV

- Trang `/customers/import` (Manager, Sales):
  - Giải thích cột, giới hạn tệp, nút tải **tệp mẫu**.
  - Ô chọn tệp `.csv`, dropdown "Người phụ trách mặc định" (mặc định là người đang đăng nhập).
  - Nút **Nhập**.
- Tệp mẫu CSV (UTF-8 có BOM) với dòng tiêu đề:
  `CustomerName,CustomerType,Email,Phone,Gender,DateOfBirth,Address,Source,OwnerUsername`
  và 2 dòng ví dụ.
- Quy tắc đọc:
  - Tối đa **2 MB** và **500 dòng dữ liệu**; vượt thì báo lỗi, không đọc tiếp.
  - Hỗ trợ dấu phẩy trong ô khi ô được bọc nháy kép, nháy kép lặp `""`; xuống dòng CRLF/LF; BOM.
  - Dòng tiêu đề bắt buộc có `CustomerName`; các cột khác thiếu thì coi như trống.
  - `CustomerType` nhận `Individual`/`Business` hoặc "Cá nhân"/"Doanh nghiệp";
    `Gender` nhận `Male`/`Female`/`Other` hoặc "Nam"/"Nữ"/"Khác".
  - `DateOfBirth` nhận `dd/MM/yyyy` hoặc `yyyy-MM-dd`.
  - `OwnerUsername` tra trong `ACCOUNT`; trống thì dùng người phụ trách mặc định; không có thì báo lỗi
    dòng đó.
- Kiểm tra từng dòng bằng đúng `CustomerFormViewModel` của form thêm khách, cộng thêm:
  - email trùng trong tệp hoặc đã có trong CSDL → lỗi dòng đó;
  - khách doanh nghiệp có giới tính/ngày sinh thì bỏ hai giá trị đó như form (không báo lỗi).
- Dòng hợp lệ được thêm, dòng lỗi **không** được thêm. Kết quả:
  - Tất cả hợp lệ: toast "Đã nhập N khách hàng." và quay về `/customers`.
  - Có dòng lỗi: ở lại trang, hiện khối tổng kết (thành công N, lỗi M) và bảng lỗi
    **dòng số / tên khách / lý do** bằng resource key, không lộ chi tiết SQL.
- Tệp rỗng, sai định dạng, không có dòng tiêu đề: báo lỗi ở đầu form, không ghi gì.

### 3.3. Phân quyền và an toàn

| Hành động | Manager | Sales | Support |
|---|---|---|---|
| Thấy checkbox / thanh thao tác | có | có | không |
| POST `/customers/bulk` | có | có | không |
| Import CSV | có | có | không |

- Mọi POST có anti-forgery token; danh sách id không được nối vào chuỗi SQL.
- Nội dung CSV là dữ liệu người dùng: luôn hiển thị qua Razor (tự encode), không `Html.Raw`.
- Không thêm thư viện; bộ đọc CSV là mã của dự án và có test riêng.

## 4. Ràng buộc kỹ thuật

- Không thêm bảng/thủ tục mới; dùng EF + `sp_SetCustomerStatus` sẵn có.
- Service không trả entity/IQueryable; controller mỏng.
- Mọi chữ trên màn hình qua resource key VI + EN.
- Tách partial: `_BulkBar`, `_ImportForm`, `_ImportResult`; trang chỉ giữ header và các `<partial>`.
- Giới hạn mới nằm trong `WorkConstants.Customers`.

## 5. Tiêu chí hoàn thành

1. Chọn 3 khách, đổi người phụ trách → cả 3 đổi, toast báo số lượng, danh sách giữ bộ lọc.
2. Chọn nhiều khách, ngừng chăm sóc → có hộp xác nhận, cả 3 chuyển inactive; chăm sóc lại được.
3. Support không thấy checkbox; gọi thẳng POST bulk bị chặn (chuyển tới trang không có quyền).
4. Import tệp 3 dòng (2 hợp lệ, 1 email trùng) → thêm 2, báo lỗi đúng dòng 4 kèm lý do.
5. Import tệp sai (thiếu `CustomerName`, quá 2 MB, quá 500 dòng) → báo lỗi rõ, không ghi dòng nào.
6. Tệp mẫu tải về mở được bằng Excel, tiếng Việt đúng.
7. `dotnet build` 0 lỗi; `dotnet test` xanh với test mới cho bộ đọc CSV, bulk và import trên SQL Server
   thật.
