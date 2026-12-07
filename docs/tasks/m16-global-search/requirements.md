# M16 - Tìm kiếm toàn cục

## 1. Mục tiêu

Một ô tìm kiếm ở topbar trả về kết quả của **bốn loại dữ liệu** cùng lúc - khách hàng, hợp đồng,
phản hồi, việc chăm sóc - thay vì chỉ gợi ý khách hàng như hiện nay. Kết quả nằm trên một trang
`/search?q=...` chia theo nhóm, mỗi nhóm có số lượng và liên kết sang danh sách tương ứng đã lọc sẵn
theo từ khoá.

Ngoài phạm vi: tìm trong hoá đơn/thanh toán, tìm trong chat, tìm trong nhật ký kiểm toán, tìm theo
ngày, tìm nâng cao nhiều điều kiện, lưu lịch sử tìm kiếm.

## 2. Hiện trạng liên quan

- Topbar đã có ô `#searchBox` (`Views/Shared/_Topbar.cshtml`) gửi `q` sang `/customers`, kèm dropdown
  gợi ý khách hàng lấy từ `/customers/suggest` (`wwwroot/js/site.js`).
- `sp_SearchCustomer`, `vw_ContractInfo`, `vw_OpenFeedback`, `vw_CareSchedule` đã có đủ cột để khớp
  từ khoá và hiển thị tiêu đề/phụ đề.
- `WorkConstants.Search.MinKeywordLength = 2`, `SuggestionCount = 8`.
- Không có bảng/view nào mới cần cho tìm kiếm.

## 3. Yêu cầu chức năng

### 3.1. Ô tìm kiếm ở topbar

1. Gõ từ 2 ký tự: dropdown gợi ý **khách hàng** như hiện tại (giữ nguyên `/customers/suggest`), dưới
   cùng có thêm dòng **"Xem tất cả kết quả cho «từ khoá»"** trỏ tới `/search?q=...`.
2. Nhấn Enter (không chọn gợi ý): đi tới `/search?q=...`.
3. Chọn một gợi ý: vẫn mở trang chi tiết khách hàng như hiện tại; Enter khi đang chọn gợi ý cũng mở
   khách hàng đó (không đổi hành vi cũ).

### 3.2. Trang `/search`

- Không có `q` hoặc `q` ngắn hơn 2 ký tự: hiện trạng thái "hãy nhập ít nhất 2 ký tự", không gọi CSDL.
- Có `q`: gọi `sp_GlobalSearch` một lần, nhận tối đa **5 dòng mỗi nhóm** và **tổng số khớp của nhóm**.
- Bốn nhóm theo thứ tự: **Khách hàng**, **Hợp đồng**, **Phản hồi**, **Việc chăm sóc**.
  - Nhóm không có kết quả: ẩn hẳn (không hiện tiêu đề rỗng).
  - Cả bốn nhóm rỗng: hiện một khối "không tìm thấy" kèm từ khoá, gợi ý thử từ khoá khác.
  - Mỗi nhóm: tiêu đề + số kết quả + tối đa 5 dòng + liên kết **"Xem tất cả N kết quả"** khi
    `Total > 5`, trỏ tới danh sách đã lọc:
    - Khách hàng → `/customers?q=...&inactive=true` (gồm cả khách đã ngừng chăm sóc, vì đó là kết quả
      của việc tìm kiếm chứ không phải danh sách đang chăm sóc).
    - Hợp đồng → `/contracts?q=...`
    - Phản hồi → `/feedbacks?q=...`
    - Việc chăm sóc → `/care?tab=log&q=...`
- Mỗi dòng kết quả: tiêu đề (tên khách / mã hợp đồng / nội dung rút gọn / nội dung việc), phụ đề
  (khách hàng, ngày, người phụ trách), badge trạng thái dùng đúng nhãn đã có, và liên kết tới trang chi
  tiết tương ứng.
- Từ khoá được giữ trong ô tìm kiếm ở topbar khi đang ở `/search`.
- `q` do người dùng nhập: luôn hiển thị qua Razor (tự HTML-encode), không `Html.Raw`, không chèn vào
  câu SQL bằng chuỗi nối.

### 3.3. Phân quyền

| Nhóm | Manager | Sales | Support |
|---|---|---|---|
| Khách hàng | có | có | có |
| Hợp đồng | có | có | không |
| Phản hồi | có | có | có |
| Việc chăm sóc | có | có | có |

Việc lọc theo vai trò nằm trong `sp_GlobalSearch` (`@Role`), không chỉ ẩn ở giao diện. Trang `/search`
yêu cầu đăng nhập.

### 3.4. Hiệu năng và lỗi

- Một lần gọi CSDL cho cả trang; không gọi 4 lần riêng.
- Lỗi CSDL: hiện khối lỗi dùng chung (`_BlockError`) với resource key, ghi log máy chủ, không lộ chi
  tiết SQL, không hiện "0 kết quả" giả.

## 4. Ràng buộc kỹ thuật

- SQL: file mới `database/09_GlobalSearch.sql`, chạy lại an toàn, thêm vào `init.sh`, `README.md`,
  `schema.md`, `TestDatabase`.
- Ứng dụng: `ISearchService`/`SearchService`, `SearchController`, ViewModel + partial view; đăng ký DI.
- Chữ trên màn hình qua resource key VI + EN.
- Không thêm thư viện.

## 5. Tiêu chí hoàn thành

1. Gõ "ABC" ở topbar → Enter → `/search?q=ABC` hiện đúng các nhóm có kết quả, số đếm khớp CSDL.
2. `david` (Support) không thấy nhóm Hợp đồng, kể cả khi gõ đúng tên khách có hợp đồng.
3. `mary` (Sales) thấy Khách hàng, Hợp đồng, Phản hồi, Việc chăm sóc.
4. "Xem tất cả" mở đúng danh sách đã lọc theo từ khoá.
5. `q` ngắn hơn 2 ký tự không gọi CSDL và hiện hướng dẫn.
6. Không tìm thấy gì → khối rỗng có từ khoá, không phải bảng trắng.
7. `dotnet build` 0 lỗi, `dotnet test` xanh, có test mới cho SQL + service + phân quyền.
