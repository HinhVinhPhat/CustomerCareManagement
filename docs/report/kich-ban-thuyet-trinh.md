# Kịch bản thuyết trình 15 phút

**Đề tài:** Hệ thống quản lý chăm sóc khách hàng
**Công nghệ:** SQL Server 2022 + ASP.NET Core MVC (.NET 10), EF Core database-first
**Thời lượng:** 15 phút nói + 5 phút Q&A

> Cách dùng: mỗi mục là một "khối" có số phút. Câu in đậm là câu chốt nên nói chậm và nhìn
> người nghe. Phần trong ngoặc vuông là ghi chú cho người nói (đừng đọc).

---

## Bảng phân bổ thời gian

| Thời gian | Nội dung | Slide / màn hình |
|---|---|---|
| 0:00 – 1:00 | Mở đầu, đặt vấn đề | Trang bìa |
| 1:00 – 2:30 | Bài toán, phạm vi, 3 vai trò | Sơ đồ nghiệp vụ |
| 2:30 – 4:30 | Phân tích: chức năng, tiến trình, ERD | BFD + DFD + ERD |
| 4:30 – 8:00 | **Thiết kế CSDL: 14 bảng và các mối quan hệ** | ERD + bảng 14 quan hệ |
| 8:00 – 10:30 | **Vì sao logic nghiệp vụ nằm trong CSDL** (view, procedure, trigger) | Ảnh SSMS chạy procedure |
| 10:30 – 13:00 | Ứng dụng web: kiến trúc MVC, bảo mật, giao diện | Ảnh các trang |
| 13:00 – 14:30 | Demo (hoặc ảnh chụp nếu không demo được) | App đang chạy |
| 14:30 – 15:00 | Kết quả, hạn chế, hướng phát triển | Slide kết luận |

---

## 1. Mở đầu (1 phút)

"Kính chào thầy/cô và các bạn. Em xin trình bày đề tài **Hệ thống quản lý chăm sóc khách hàng**.

Vấn đề của một doanh nghiệp bán hàng – dịch vụ là: khách hàng, hợp đồng, lịch sử liên hệ, lịch
chăm sóc và phản hồi khiếu nại đang nằm rải rác ở Excel và sổ tay. Hệ quả là không biết khách nào
sắp hết hợp đồng, phản hồi nào đã quá hạn, và khi dữ liệu sai thì không biết ai đã sửa.

Đề tài của em giải quyết ba việc: **một cơ sở dữ liệu quan hệ làm nguồn dữ liệu duy nhất**, **đặt
các quy tắc nghiệp vụ ngay trong cơ sở dữ liệu** để mọi đường truy cập đều không phá được dữ liệu,
và **một ứng dụng web** để ba nhóm nhân viên thao tác hằng ngày."

---

## 2. Bài toán, phạm vi, vai trò (1,5 phút)

- Nghiệp vụ gồm: quản lý khách hàng (cá nhân/doanh nghiệp, hạng Bạc – Vàng – Kim cương), hợp đồng
  dịch vụ nhiều dòng sản phẩm, nhật ký liên hệ, lịch chăm sóc có điểm hài lòng, phản hồi/khiếu nại
  có hạn xử lý, báo cáo doanh thu và nhật ký hệ thống.
- Ba vai trò, phân quyền ngay từ menu đến câu lệnh SQL:
  - **Manager (quản lý):** toàn quyền, quản trị nhân viên – tài khoản – sản phẩm, xem nhật ký.
  - **Sales (kinh doanh):** khách hàng và hợp đồng, ghi nhận liên hệ, xem doanh thu.
  - **Support (chăm sóc):** ghi liên hệ, chăm sóc, xử lý phản hồi; chỉ xem khách hàng và hợp đồng.
- Phạm vi: một doanh nghiệp, một chi nhánh. **Không** làm thanh toán trực tuyến, hóa đơn, nhiều
  chi nhánh — đây là giới hạn có chủ ý để đề tài gọn và đúng yêu cầu.

Câu chốt: **"Bài toán không khó ở giao diện, mà khó ở chỗ dữ liệu phải luôn đúng dù ai nhập."**

---

## 3. Phân tích (2 phút)

Nói theo thứ tự ba sản phẩm phân tích, mỗi thứ ~30 giây:

1. **Biểu đồ phân cấp chức năng (BFD):** chia hệ thống thành 5 nhóm: quản trị danh mục, quản lý
   khách hàng, quản lý hợp đồng, chăm sóc – phản hồi, báo cáo.
2. **Biểu đồ luồng dữ liệu (DFD):** mức ngữ cảnh (hệ thống với 3 tác nhân ngoài: khách hàng,
   nhân viên, quản lý) rồi mức đỉnh tách theo từng tiến trình. Mỗi tiến trình được mô tả bằng
   dòng "dữ liệu vào → xử lý → dữ liệu ra → kho dữ liệu đọc/ghi".
3. **Mô hình thực thể liên kết (ERD):** từ bảng tiến trình đó rút ra 14 thực thể, xác định thuộc
   tính, khóa, bạc liên kết 1-1, 1-n, n-n. ERD là cầu nối giữa nghiệp vụ và bảng vật lý.

Câu chốt: **"DFD trả lời câu hỏi 'xử lý cái gì, ghi vào đâu'; ERD trả lời 'lưu cái gì, liên kết
với cái gì'."**

---

## 4. Thiết kế cơ sở dữ liệu: 14 bảng và quan hệ (3,5 phút) — phần trọng tâm

### 4.1. Cách trình bày 14 bảng: chia 4 nhóm, đừng đọc lần lượt

| Nhóm | Bảng | Ý nghĩa |
|---|---|---|
| Tổ chức | `DEPARTMENT`, `EMPLOYEE`, `ACCOUNT` | Phòng ban → nhân viên → tài khoản đăng nhập |
| Địa chỉ | `PROVINCE`, `WARD` | Danh mục tỉnh/phường hai cấp theo dữ liệu hiện hành |
| Nghiệp vụ chính | `CUSTOMER`, `CONTRACT`, `CONTRACT_DETAIL`, `PRODUCT_SERVICE` | Khách hàng, hợp đồng và dòng chi tiết |
| Tương tác | `CONTACT`, `CARE`, `FEEDBACK` | Liên hệ, chăm sóc, phản hồi |
| Hệ thống | `AUDIT_LOG`, `SETTINGS` | Nhật ký thao tác, tùy chọn ngôn ngữ/giao diện |

Nói: "14 bảng này không phải 14 bảng rời. Chúng chỉ có 4 kiểu quan hệ, và cả 4 kiểu đều có ví dụ
trong đề tài:"

### 4.2. Bốn kiểu quan hệ — đây là phần giám khảo hay hỏi

1. **1-1: `EMPLOYEE` – `ACCOUNT`.** Mỗi nhân viên có tối đa một tài khoản; ràng buộc bằng khóa
   ngoại **unique** `EmployeeID` trong `ACCOUNT`. Nhờ vậy không thể tạo hai tài khoản cho một người.
2. **1-n: `DEPARTMENT` 1-n `EMPLOYEE`, `CUSTOMER` 1-n `CONTRACT` / `CONTACT` / `CARE` /
   `FEEDBACK`.** Khóa chính bảng phía "một" được đưa sang bảng phía "nhiều" làm khóa ngoại.
   Ví dụ: `CONTRACT.CustomerID` trỏ về `CUSTOMER.CustomerID`, có `ON DELETE` theo quy tắc.
3. **n-n: `CONTRACT` – `PRODUCT_SERVICE` qua bảng trung gian `CONTRACT_DETAIL`.** Bảng trung gian
   có khóa chính **gộp** `(ContractID, ProductID)` nên một sản phẩm không thể xuất hiện hai lần
   trong cùng một hợp đồng; nó còn mang thuộc tính riêng của quan hệ là `Quantity` và `UnitPrice`
   (giá tại thời điểm ký, có thể khác giá niêm yết — đây là chỗ thể hiện chiết khấu).
4. **Quan hệ tùy chọn (0..1):** `CUSTOMER.ProvinceCode` / `WardCode` được phép NULL vì khách hàng
   cũ có thể chỉ có địa chỉ dạng văn bản. Ứng dụng kiểm tra phường phải thuộc tỉnh đã chọn —
   ràng buộc này không viết được bằng khóa ngoại đơn thuần, phải kiểm tra ở tầng ứng dụng.

### 4.3. Vài ràng buộc toàn vẹn đáng nói (lấy 3 ví dụ, đừng đọc hết)

- `CUSTOMER`: **bắt buộc có email hoặc số điện thoại**; email **unique khi khác NULL** (nhiều khách
  không có email vẫn hợp lệ); khách doanh nghiệp **không có** giới tính/ngày sinh.
- `CONTRACT`: `EndDate >= SignDate`.
- `FEEDBACK`: `CHECK` ràng buộc **chỉ trạng thái "New" mới được chưa có nhân viên phụ trách** — quy
  tắc "phản hồi phải có người xử lý" được ép ngay ở mức bảng.
- `SETTINGS`: `CHECK` ràng buộc cả **tên khóa lẫn kiểu dữ liệu lẫn miền giá trị**, nên không thể
  ghi `PageSize = "abc"` dù dùng công cụ SQL nào.
- Chuẩn hóa: các quan hệ đều đạt **3NF/BCNF**, không có thuộc tính phụ thuộc bắc cầu, không lưu
  giá trị tính sẵn trùng lặp (ví dụ tổng tiền hợp đồng do trigger tính, hạng khách do trigger xếp).

Câu chốt cho mục này: **"Khóa ngoại giữ cho dữ liệu không mồ côi, CHECK giữ cho dữ liệu không vô
nghĩa, UNIQUE giữ cho dữ liệu không trùng."**

---

## 5. Logic nghiệp vụ nằm trong CSDL (2,5 phút) — điểm khác biệt của đề tài

"Đây là phần em muốn nhấn mạnh nhất. Em **không** viết quy tắc nghiệp vụ trong C#, mà đặt trong
SQL Server, vì dữ liệu có thể bị sửa từ nhiều đường: ứng dụng web, SSMS, script nhập liệu. Nếu quy
tắc chỉ nằm ở ứng dụng thì đường thứ hai và thứ ba sẽ phá dữ liệu."

| Đối tượng | Số lượng | Ví dụ tiêu biểu |
|---|---|---|
| **Khung nhìn (view)** | 9 | `vw_ContractInfo` (hợp đồng kèm số ngày còn lại), `vw_OpenFeedback` (phản hồi còn mở + cờ quá hạn), `vw_CareSchedule` (lịch hẹn 7 ngày tới, chia Quá hạn / Hôm nay / Sắp tới) |
| **Thủ tục (procedure)** | 12 | `sp_AddContract` (nhận chi tiết dạng JSON, kiểm tra rồi ghi trong **một transaction**), `sp_SignContract`, `sp_RenewContract`, `sp_CancelContract`, `sp_SearchCustomer` (lọc + sắp xếp + phân trang ngay trong DB) |
| **Hàm (function)** | 4 | `fn_CustomerTier` (tổng doanh số → hạng), `fn_ContractDaysRemaining` |
| **Trigger** | 9 | Tự tính `CONTRACT.TotalValue`, tự xếp lại hạng khách, tự điền `ResolvedDate`, tự ghi `AUDIT_LOG`, chặn xóa khách còn hợp đồng |

Ba ví dụ nên kể (mỗi ví dụ ~20 giây):

1. **Tổng tiền hợp đồng:** người dùng không bao giờ nhập `TotalValue`. Thêm/sửa/xóa một dòng chi
   tiết là trigger `trg_ContractDetail_UpdateTotal` tính lại tổng, rồi trigger trên `CONTRACT` xếp
   lại hạng khách hàng. Nhờ vậy báo cáo doanh thu không bao giờ lệch với chi tiết.
2. **Chặn xóa khách hàng:** `CUSTOMER` dùng trigger `INSTEAD OF DELETE`. Còn hợp đồng thì chặn và
   trả mã lỗi 50005; hết hợp đồng thì xóa mềm (`IsActive = 0`) — lịch sử chăm sóc vẫn giữ.
3. **Nhật ký kiểm toán:** mọi thay đổi trên hợp đồng, phản hồi, sản phẩm, nhân viên, tài khoản đều
   được trigger ghi vào `AUDIT_LOG` kèm người thực hiện. Trigger tuyệt đối **không** ghi mật khẩu.

**Mã lỗi nghiệp vụ:** 15 mã tự định nghĩa `50001`–`50015` (ví dụ 50013 hợp đồng không tồn tại,
50014 trạng thái hợp đồng không cho phép thao tác, 50004 phản hồi chưa có người phụ trách). Ứng
dụng bắt `SqlException.Number` và dịch thành câu tiếng Việt cho người dùng; lỗi lạ thì ghi log và
hiện thông báo chung — **không bao giờ hiện câu lỗi SQL thô**.

**Năm file SQL chạy theo thứ tự:** `01` tạo bảng, `02` hàm/khung nhìn/thủ tục/trigger, `03` dữ
liệu mẫu, `04` tạo login ứng dụng `app_ccm` (không dùng `sa`), `05` danh mục tỉnh/phường và an toàn
khi chạy lại.

Câu chốt: **"CSDL ở đây không phải chỗ chứa dữ liệu, mà là nơi thực thi luật của nghiệp vụ."**

---

## 6. Ứng dụng web (2,5 phút)

- **Kiến trúc:** một project ASP.NET Core MVC, theo mẫu 3 lớp:
  - **Controller** mỏng: nhận request, kiểm tra quyền và `ModelState`, gọi Service, trả View.
    Không có SQL trong Controller.
  - **Service** (`ICustomerService`, `IContractService`, …): gọi view/thủ tục, chuẩn hóa dữ liệu,
    đổi lỗi SQL thành lỗi nghiệp vụ. Không trả `IQueryable` hay entity đang được theo dõi.
  - **View**: Razor thuần hiển thị, mỗi trang chia thành partial (bộ lọc, bảng, form, thẻ tổng
    hợp) chứ không viết một file dài.
- **EF Core theo hướng database-first:** sinh model từ CSDL đã thiết kế (`dotnet ef dbcontext
  scaffold`), **không dùng migration**. Lý do: trigger và thủ tục không thể sinh bằng migration,
  mà đề tài đặt logic ở đó. Đổi lại, mọi thay đổi schema phải sửa file SQL rồi sinh lại model —
  đúng một nguồn sự thật.
- Hai chỗ EF Core "vênh" với trigger, em đã xử lý:
  - EF mặc định thêm mệnh đề `OUTPUT` khi ghi, mà bảng có trigger sẽ báo lỗi 334 → tắt bằng
    `UseSqlOutputClause(false)`.
  - Trigger ghi nhật ký cần biết ai thao tác → mỗi lần mở kết nối, ứng dụng đặt
    `SESSION_CONTEXT('EmployeeID')` bằng interceptor; nếu không, nhật ký sẽ ghi người dùng là NULL.
- **Bảo mật:**
  - Mật khẩu băm bằng `PasswordHasher` (không lưu plaintext, không ghi log mật khẩu).
  - Đăng nhập bằng cookie, thông tin người dùng và vai trò lấy từ **claim**, không lấy từ form.
  - `[Authorize(Roles = ...)]` ở Controller/Action — ẩn nút chỉ là phụ, chặn thật ở server.
  - Mọi form POST có anti-forgery token (CSRF); Razor tự HTML-encode nên không có XSS.
  - Login ứng dụng là `app_ccm` với quyền tối thiểu, không dùng `sa`.
- **Giao diện:** thanh điều hướng trái theo vai trò, thanh trên có tìm kiếm nhanh và chuông thông
  báo; màu sắc khai báo một lần bằng biến CSS, có **giao diện sáng/tối**; **song ngữ Việt – Anh**
  bằng file tài nguyên `.resx` và cookie ngôn ngữ, mặc định tiếng Việt; responsive 3 mức: máy tính,
  máy tính bảng, điện thoại (bảng dữ liệu chuyển thành dạng thẻ). Mọi kết quả thao tác hiện bằng
  toast, không dùng `alert()`.
- **Triển khai:** `docker compose up` dựng 3 thành phần: SQL Server 2022, dịch vụ nạp dữ liệu một
  lần (không xóa dữ liệu khi khởi động lại), và web. Chạy được trên máy khác mà không cần cài SQL
  Server.

---

## 7. Demo 90 giây (nếu được demo trực tiếp)

Kịch bản demo ngắn, đúng thứ tự, mỗi bước một câu nói:

1. Đăng nhập `mary` (Sales) → thấy menu ít hơn `susan` (Manager) ⇒ **phân quyền**.
2. Mở danh sách khách hàng, lọc theo hạng + nhân viên phụ trách, đổi trang ⇒ **phân trang trong
   thủ tục**.
3. Tạo hợp đồng 2 dòng sản phẩm ⇒ tổng tiền và hạng khách tự đổi (không nhập tay).
4. Thử xóa khách còn hợp đồng ⇒ hiện thông báo lỗi nghiệp vụ 50005 bằng tiếng Việt.
5. Mở trang Nhật ký ⇒ thấy đúng dòng vừa thao tác, đúng tên nhân viên ⇒ **trigger + session
   context**.
6. Đổi ngôn ngữ sang English và bật giao diện tối ⇒ **i18n + theme**.

Nếu không demo được thì dùng ảnh chụp trong báo cáo, nói y hệt các bước trên.

---

## 8. Kết quả, hạn chế, hướng phát triển (30 giây)

- **Kết quả:** CSDL 14 quan hệ đạt chuẩn hóa, 9 khung nhìn, 12 thủ tục, 4 hàm, 9 trigger, 15 mã
  lỗi nghiệp vụ; ứng dụng web 3 vai trò, song ngữ, chạy bằng Docker; đã kiểm thử trên SQL Server
  thật (cơ sở dữ liệu kiểm thử riêng, không dùng InMemory/SQLite).
- **Hạn chế:** một chi nhánh; chưa tích hợp tổng đài/Zalo/email; chưa có kế toán – hóa đơn – thanh
  toán trực tuyến (ngoài phạm vi đã xác định).
- **Hướng phát triển:** thông báo chủ động khi hợp đồng sắp hết hạn / phản hồi quá hạn; báo cáo
  xu hướng nhiều năm và dự báo doanh thu; nhật ký đọc dữ liệu, sao lưu – phục hồi tự động.

Câu kết: **"Điều em học được nhiều nhất là: thiết kế kỹ từ đầu và đặt luật nghiệp vụ ở nơi dữ liệu
sống giúp giảm rất nhiều công sửa lỗi về sau."** Rồi cảm ơn và mời đặt câu hỏi.

---

## 9. Chuẩn bị Q&A (5 phút) — học thuộc ý, không học thuộc lời

**1. Vì sao chọn database-first thay vì code-first/migration?**
Vì logic nằm trong trigger, thủ tục, khung nhìn — migration của EF không sinh được những đối tượng
này. Thêm nữa, một file SQL là nguồn duy nhất, đối chiếu được với chương thiết kế trong báo cáo;
với migration thì schema là hệ quả của hàng chục file chồng lên nhau, rất khó giải thích.

**2. Vì sao đặt nghiệp vụ trong trigger mà không trong code?**
Để mọi đường ghi đều tuân luật: ứng dụng, SSMS, script nhập dữ liệu. Nếu đặt trong code thì một
lệnh UPDATE tay trong SSMS sẽ làm tổng tiền sai ngay.

**3. Vậy nhược điểm của trigger là gì?**
Khó gỡ lỗi, ẩn với người đọc code, và ảnh hưởng hiệu năng khi ghi nhiều. Cách em giảm thiểu: chỉ
dùng cho 3 loại việc — tính giá trị dẫn xuất, ghi nhật ký, chặn thao tác sai; mọi thứ khác đưa vào
thủ tục có tham số rõ ràng. Trigger "tính lại tổng" chạy theo tập hợp, không lặp từng dòng.

**4. Chuẩn hóa đến đâu?**
3NF, kiểm tra thêm BCNF. Không có phụ thuộc bắc cầu; các giá trị dẫn xuất (tổng tiền, hạng khách,
ngày hoàn tất) cố ý không lưu dư mà do trigger/CSDL tính để tránh lệch.

**5. `TotalValue` lưu sẵn có vi phạm chuẩn hóa không?**
Đó là giá trị dẫn xuất, chấp nhận lưu để báo cáo nhanh, nhưng **chỉ một nơi được ghi** là trigger,
nên không có nguy cơ hai nguồn sự thật.

**6. Khóa ngoại có ảnh hưởng hiệu năng không? Có đánh index gì?**
Có index trên khóa ngoại hay dùng để join/lọc, ví dụ `IX_Ward_Province` cho combobox tỉnh → phường;
các unique index vừa bảo đảm tính đúng vừa tăng tốc tra cứu (email, username, tên sản phẩm...).

**7. Nếu hai nhân viên cùng sửa một hợp đồng?**
Các thao tác quan trọng đi qua thủ tục, kiểm tra trạng thái hợp lệ bên trong transaction, và
chuyển trạng thái chỉ cho phép theo đúng luật (Pending → Active → hủy/gia hạn). Trạng thái sai bị
chặn bằng mã 50014.

**8. Bảo mật: mật khẩu lưu thế nào? Có chống SQL Injection không?**
Băm bằng `PasswordHasher` (PBKDF2), không lưu plaintext, không ghi log. Mọi truy vấn dùng tham số
hoặc thủ tục, không nối chuỗi. Form có anti-forgery token, phân quyền kiểm tra ở server.

**9. Vì sao có cả phân quyền trong CSDL lẫn trong ứng dụng?**
Trong ứng dụng là phân quyền thật (theo vai trò trong cookie). Ba role SQL (`role_Manager`,
`role_Sales`, `role_Support`) để minh họa phân quyền ở mức CSDL; tài khoản web `app_ccm` có quyền
tối thiểu cần thiết, không dùng `sa`.

**10. `sp_ExpireContracts` chạy tự động chưa?**
SQL Server không có SQL Agent trong môi trường này, nên ứng dụng gọi thủ tục lúc khởi động và mỗi
ngày một lần bằng `BackgroundService`.

**11. Vì sao không tách REST API riêng?**
Yêu cầu là một ứng dụng web MVC; một project giúp giảm phức tạp triển khai, và mọi endpoint đã có
Controller thay thế. Nếu cần dùng lại cho mobile thì mới tách API.

**12. Điểm mạnh và điểm yếu lớn nhất của đồ án?**
Mạnh: dữ liệu luôn đúng nhờ ràng buộc + trigger + thủ tục, có nhật ký kiểm toán. Yếu: chưa có kiểm
thử tự động cho giao diện và chưa hỗ trợ nhiều chi nhánh.

---

## 10. Mẹo trình bày

- 15 phút là **ít**; mỗi slide tối đa 5 dòng chữ, phần còn lại nói. Nếu bí thời gian, cắt mục 3
  (phân tích) xuống 1 phút và giữ nguyên mục 4–5 vì đó là phần đặc trưng của đề tài CSDL.
- Chuẩn bị sẵn SSMS mở đúng 1 file: một khung chạy `sp_MonthlyRevenue` và một khung xem
  `AUDIT_LOG` — hai thứ này chứng minh mạnh nhất rằng logic ở trong DB.
- Nếu bị hỏi câu mình không chắc: nói "phần này em chưa làm, hướng làm sẽ là …" thay vì đoán.
- Con số nên nhớ: **14 bảng, 9 view, 12 thủ tục, 4 hàm, 9 trigger, 15 mã lỗi, 5 file SQL, 3 vai
  trò**.
