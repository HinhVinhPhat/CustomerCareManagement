# Kịch bản thuyết trình chi tiết 15 phút (lời nói từng câu)

**Đề tài:** Hệ thống quản lý chăm sóc khách hàng
**Công nghệ:** SQL Server 2022 + ASP.NET Core MVC (.NET 10), EF Core database-first

> Quy ước trong file này:
> - Chữ thường, không ngoặc = **lời nói, đọc gần như nguyên văn**.
> - `[ ... ]` = ghi chú việc làm trên màn hình, KHÔNG đọc.
> - **Đậm** = chỗ nhấn giọng, nói chậm lại.
> - `→` = câu chuyển ý sang slide sau.

---

## SLIDE 1 — Trang bìa (0:00 – 0:45)

[Đứng yên, nhìn khán giả, chờ màn hình hiện bìa rồi mới nói]

Kính thưa thầy, cô và các bạn. Em là …………, học lớp ………….
Hôm nay em xin trình bày đề tài: **Hệ thống quản lý chăm sóc khách hàng**.
Báo cáo của em gồm bốn phần: thứ nhất là bài toán và phạm vi, thứ hai là phân tích hệ thống,
thứ ba là thiết kế cơ sở dữ liệu và ứng dụng web, và cuối cùng là kết quả, hạn chế và hướng
phát triển.

[Chuyển slide]

---

## SLIDE 2 — Đặt vấn đề (0:45 – 2:00)

Trước khi vào phần chính, em xin nói vì sao em chọn đề tài này.

Một doanh nghiệp bán hàng và dịch vụ thường quản lý khách hàng bằng Excel và sổ tay.
Cách làm đó dẫn tới bốn vấn đề rất cụ thể.

Một là **không biết hợp đồng nào sắp hết hạn**, nên mất cơ hội gia hạn.
Hai là **không biết phản hồi nào đã quá hạn xử lý**, nên khách hàng bỏ đi mà mình không biết.
Ba là **dữ liệu bị nhập trùng**, cùng một khách hàng nằm ở ba file khác nhau.
Và bốn, quan trọng nhất: khi phát hiện một con số sai, **không ai biết ai đã sửa, sửa lúc nào**.

Đề tài của em giải quyết ba việc, tương ứng với ba câu chốt.

Thứ nhất, xây dựng **một cơ sở dữ liệu quan hệ duy nhất** làm nguồn dữ liệu cho toàn hệ thống.
Thứ hai, **đặt các quy tắc nghiệp vụ ngay trong cơ sở dữ liệu**, để dù dữ liệu được nhập từ ứng
dụng web, từ công cụ SQL hay từ script nhập liệu, thì cũng không phá được tính đúng đắn.
Thứ ba, xây dựng **một ứng dụng web** để ba nhóm nhân viên thao tác hằng ngày.

[Chuyển slide]

---

## SLIDE 3 — Phạm vi và ba vai trò (2:00 – 3:15)

Về phạm vi, hệ thống phục vụ **một doanh nghiệp, một chi nhánh**, gồm các nghiệp vụ:
quản lý khách hàng cá nhân và doanh nghiệp theo hạng Bạc, Vàng, Kim cương;
quản lý hợp đồng có nhiều dòng sản phẩm; ghi nhận lịch sử liên hệ; lên lịch chăm sóc có điểm
hài lòng; tiếp nhận phản hồi, khiếu nại có hạn xử lý; và báo cáo doanh thu, nhật ký hệ thống.

Hệ thống có **ba vai trò**, và quyền được kiểm tra từ menu cho tới câu lệnh SQL.

**Quản lý** – Manager: toàn quyền, quản trị nhân viên, tài khoản, sản phẩm, xem nhật ký hệ thống.
**Kinh doanh** – Sales: quản lý khách hàng và hợp đồng, ghi nhận liên hệ, xem doanh thu.
**Chăm sóc khách hàng** – Support: ghi liên hệ, chăm sóc, xử lý phản hồi, nhưng **chỉ được xem**
khách hàng và hợp đồng, không sửa.

Em cũng xin nói rõ phần **ngoài phạm vi**: hệ thống không có thanh toán trực tuyến, không có
kế toán – hóa đơn, không hỗ trợ nhiều chi nhánh. Đây là giới hạn có chủ ý, để đề tài gọn và đi
sâu vào phần cơ sở dữ liệu.

[Chuyển slide]

---

## SLIDE 4 — Phân tích hệ thống (3:15 – 5:00)

PHẦN HAI. Em phân tích hệ thống theo ba bước của phương pháp phân tích thiết kế: từ chức năng,
tới luồng dữ liệu, rồi tới mô hình dữ liệu.

**Bước một: biểu đồ phân cấp chức năng.** Em chia hệ thống thành năm nhóm chức năng:
quản trị danh mục; quản lý khách hàng; quản lý hợp đồng; chăm sóc và phản hồi; và báo cáo.
Mỗi nhóm lại chia thành các chức năng lá, ví dụ nhóm hợp đồng gồm: tạo hợp đồng, ký hợp đồng,
gia hạn, hủy hợp đồng và tra cứu.

**Bước hai: biểu đồ luồng dữ liệu.** Ở mức ngữ cảnh, hệ thống trao đổi dữ liệu với ba tác nhân
bên ngoài: khách hàng, nhân viên và quản lý. Ở mức đỉnh, em tách thành các tiến trình, và mỗi
tiến trình được mô tả bằng bốn ý: dữ liệu vào là gì, xử lý gì, dữ liệu ra là gì, và đọc ghi vào
kho dữ liệu nào. Ví dụ tiến trình xử lý phản hồi: dữ liệu vào là nội dung phản hồi, xử lý là
phân công người phụ trách và theo dõi hạn, dữ liệu ra là trạng thái phản hồi, và kho dữ liệu là
bảng phản hồi cùng bảng nhật ký.

**Bước ba: mô hình thực thể liên kết.** Từ bảng tiến trình đó, em rút ra **mười bốn thực thể**,
xác định thuộc tính, khóa chính, khóa ngoại và bạc liên kết một-một, một-nhiều, nhiều-nhiều.
Mô hình này là cầu nối giữa nghiệp vụ và các bảng vật lý trong SQL Server.

Nói ngắn gọn: **biểu đồ luồng dữ liệu trả lời câu hỏi "xử lý cái gì, ghi vào đâu";
mô hình thực thể liên kết trả lời câu hỏi "lưu cái gì, liên kết với cái gì".**

[Chuyển slide — màn hình hiện ERD]

---

## SLIDE 5 — Cơ sở dữ liệu: 14 bảng và các mối quan hệ (5:00 – 8:30)

PHẦN BA. Đây là phần trọng tâm của đề tài.

Cơ sở dữ liệu của em tên là CustomerCareDB, chạy trên SQL Server 2022, gồm **mười bốn bảng**.
Em không đọc lần lượt mười bốn bảng, mà chia thành năm nhóm cho dễ theo dõi.

**Nhóm tổ chức** gồm phòng ban, nhân viên và tài khoản.
**Nhóm địa chỉ** gồm tỉnh và phường, theo cấu trúc hai cấp hiện hành.
**Nhóm nghiệp vụ chính** gồm khách hàng, hợp đồng, dòng chi tiết hợp đồng và sản phẩm dịch vụ.
**Nhóm tương tác** gồm liên hệ, chăm sóc và phản hồi.
**Nhóm hệ thống** gồm nhật ký thao tác và bảng tùy chọn.

[Chỉ tay lên ERD]

Mười bốn bảng này không rời rạc. Chúng chỉ có **bốn kiểu quan hệ**, và cả bốn kiểu đều có ví dụ
ngay trong đề tài.

**Kiểu thứ nhất, một-một:** giữa nhân viên và tài khoản. Mỗi nhân viên có tối đa một tài khoản,
và em ép điều này bằng cách đặt **ràng buộc duy nhất** lên cột mã nhân viên trong bảng tài khoản.
Nhờ vậy không thể tạo hai tài khoản cho cùng một người.

**Kiểu thứ hai, một-nhiều:** phòng ban có nhiều nhân viên; một khách hàng có nhiều hợp đồng,
nhiều lần liên hệ, nhiều lần chăm sóc và nhiều phản hồi. Cách làm là đưa khóa chính của bảng phía
"một" sang bảng phía "nhiều" làm khóa ngoại. Ví dụ trong bảng hợp đồng có cột mã khách hàng trỏ
về bảng khách hàng.

**Kiểu thứ ba, nhiều-nhiều:** giữa hợp đồng và sản phẩm, thông qua bảng trung gian là dòng chi
tiết hợp đồng. Bảng trung gian này có **khóa chính gộp** gồm mã hợp đồng và mã sản phẩm, nên một
sản phẩm không thể xuất hiện hai lần trong cùng một hợp đồng. Điều đáng nói là bảng trung gian
còn mang **thuộc tính riêng của quan hệ**: số lượng, và đơn giá tại thời điểm ký. Đơn giá lưu ở
đây có thể khác giá niêm yết của sản phẩm, và đó chính là chỗ thể hiện chiết khấu cho khách.

**Kiểu thứ tư, quan hệ tùy chọn:** cột mã tỉnh và mã phường trong bảng khách hàng được phép để
trống, vì khách hàng cũ có thể chỉ có địa chỉ dạng văn bản tự do. Ứng dụng sẽ kiểm tra phường phải
thuộc tỉnh đã chọn – ràng buộc này không viết được bằng khóa ngoại đơn thuần.

Ngoài khóa, em đặt nhiều **ràng buộc toàn vẹn**. Em xin nêu bốn ví dụ tiêu biểu.

Thứ nhất, khách hàng **bắt buộc có email hoặc số điện thoại**, không được trống cả hai.
Thứ hai, email là duy nhất nhưng **chỉ khi khác rỗng**, nên nhiều khách không có email vẫn hợp lệ;
và khách doanh nghiệp thì **không có** giới tính hay ngày sinh.
Thứ ba, ngày kết thúc hợp đồng không được trước ngày ký.
Thứ tư, với bảng phản hồi, em ràng buộc **chỉ trạng thái "New" mới được chưa có nhân viên phụ
trách** – tức là quy tắc "phản hồi phải có người xử lý" được ép ngay ở mức bảng.

Về chuẩn hóa, các quan hệ đều đạt **dạng chuẩn ba, kiểm tra thêm BCNF**: không có thuộc tính phụ
thuộc bắc cầu, không lặp nhóm dữ liệu, và các giá trị tính sẵn không bị lưu trùng ở nhiều nơi.

Câu chốt của phần này là: **khóa ngoại giữ cho dữ liệu không mồ côi, ràng buộc kiểm tra giữ cho
dữ liệu không vô nghĩa, ràng buộc duy nhất giữ cho dữ liệu không trùng.**

[Chuyển slide]

---

## SLIDE 6 — Logic nghiệp vụ nằm trong cơ sở dữ liệu (8:30 – 11:00)

Đây là phần em muốn nhấn mạnh nhất, và cũng là điểm khác biệt của đề tài so với một bài làm
thông thường.

Em **không** viết quy tắc nghiệp vụ trong C#, mà đặt trong SQL Server. Lý do rất thực tế: dữ liệu
có thể bị thay đổi từ ba đường – ứng dụng web, công cụ SQL, và script nhập liệu. Nếu quy tắc chỉ
nằm trong ứng dụng thì hai đường còn lại sẽ phá dữ liệu, và không ai phát hiện.

Cụ thể, cơ sở dữ liệu của em có: **chín khung nhìn, mười hai thủ tục, bốn hàm và chín trigger.**

**Khung nhìn** là các câu truy vấn đóng gói sẵn. Ví dụ khung nhìn thông tin hợp đồng trả về cả số
ngày còn lại của hợp đồng; khung nhìn phản hồi đang mở trả về cờ quá hạn; khung nhìn lịch chăm sóc
trả về lịch hẹn trong bảy ngày tới và tự phân loại thành "quá hạn", "hôm nay" hay "sắp tới".
Ứng dụng chỉ đọc khung nhìn, không tự viết lại phép join.

**Thủ tục** là nơi xử lý các nghiệp vụ có nhiều bước. Ví dụ thủ tục thêm hợp đồng nhận danh sách
chi tiết dưới dạng JSON, kiểm tra khách hàng, kiểm tra sản phẩm, kiểm tra số lượng, rồi ghi hợp
đồng và các dòng chi tiết **trong cùng một transaction**. Có thủ tục riêng cho ký, gia hạn, hủy
hợp đồng. Có thủ tục tìm kiếm khách hàng làm luôn việc lọc, sắp xếp và phân trang ngay trong cơ sở
dữ liệu, nên ứng dụng không phải tải toàn bộ bảng về rồi mới cắt trang.

**Ba trigger quan trọng nhất**, em xin kể ba ví dụ.

Ví dụ một, **tổng tiền hợp đồng**. Người dùng không bao giờ nhập tổng tiền. Khi thêm, sửa hay xóa
một dòng chi tiết, trigger trên bảng chi tiết tự tính lại tổng tiền của hợp đồng; sau đó trigger
trên bảng hợp đồng tự xếp lại hạng khách hàng theo tổng doanh số. Nhờ vậy, báo cáo doanh thu không
bao giờ lệch so với chi tiết hợp đồng.

Ví dụ hai, **chặn xóa khách hàng**. Bảng khách hàng dùng trigger thay thế lệnh xóa. Nếu khách còn
hợp đồng thì lệnh bị chặn và trả về mã lỗi 50005; nếu không còn hợp đồng thì hệ thống chuyển sang
xóa mềm, tức là đánh dấu ngừng chăm sóc, để vẫn giữ được lịch sử.

Ví dụ ba, **nhật ký kiểm toán**. Mọi thay đổi trên hợp đồng, phản hồi, sản phẩm, nhân viên và tài
khoản đều được trigger ghi vào bảng nhật ký, kèm người thực hiện và thời điểm. Trigger tuyệt đối
không ghi mật khẩu.

Về **báo lỗi**, em tự định nghĩa **mười lăm mã lỗi nghiệp vụ**, từ 50001 đến 50015. Ví dụ mã 50013
là hợp đồng không tồn tại, 50014 là trạng thái hợp đồng không cho phép thao tác, 50004 là phản hồi
chưa có người phụ trách. Ứng dụng bắt mã lỗi và dịch thành câu tiếng Việt cho người dùng; lỗi
không nhận diện được thì ghi log và hiện thông báo chung, **không bao giờ hiện câu lỗi SQL thô**
vì vừa khó hiểu vừa lộ cấu trúc bảng.

Toàn bộ cơ sở dữ liệu được tạo bằng **năm file SQL chạy theo thứ tự**: file một tạo bảng, file hai
tạo hàm, khung nhìn, thủ tục và trigger, file ba nạp dữ liệu mẫu, file bốn tạo tài khoản ứng dụng,
file năm nạp danh mục tỉnh phường. Tài khoản ứng dụng kết nối cơ sở dữ liệu là tài khoản quyền tối
thiểu, **không dùng tài khoản quản trị tối cao**.

Câu chốt: **cơ sở dữ liệu ở đây không phải chỗ chứa dữ liệu, mà là nơi thực thi luật của nghiệp vụ.**

[Chuyển slide]

---

## SLIDE 7 — Ứng dụng web (11:00 – 13:00)

PHẦN BỐN. Ứng dụng web được xây dựng trên ASP.NET Core MVC, phiên bản .NET 10, kết nối SQL Server
qua Entity Framework Core theo hướng **database-first**.

Kiến trúc gồm ba lớp, và em giữ đúng ranh giới giữa ba lớp.

**Controller** chỉ làm bốn việc: nhận yêu cầu, kiểm tra quyền, kiểm tra dữ liệu nhập, gọi Service
rồi trả về giao diện. Trong Controller **không có một dòng SQL nào**.
**Service** là nơi gọi khung nhìn và thủ tục, chuẩn hóa dữ liệu, và chuyển lỗi của SQL thành lỗi
nghiệp vụ. Service không trả về đối tượng còn đang bị theo dõi bởi Entity Framework, để tránh ghi
nhầm dữ liệu.
**View** là Razor, chỉ hiển thị. Mỗi trang được chia thành nhiều phần nhỏ như bộ lọc, bảng, biểu
mẫu, thẻ tổng hợp, chứ không viết thành một file dài.

Về **Entity Framework Core**, em dùng hướng database-first, tức là sinh lớp thực thể từ cơ sở dữ
liệu đã thiết kế, **không dùng migration**. Lý do: migration không sinh được trigger và thủ tục,
mà đề tài đặt logic ở đó. Đổi lại, mọi thay đổi cấu trúc phải sửa file SQL rồi sinh lại lớp thực
thể, nên chỉ có **một nguồn sự thật**.

Có hai chỗ Entity Framework "vênh" với trigger, và em đã xử lý. Thứ nhất, Entity Framework mặc
định thêm mệnh đề OUTPUT khi ghi dữ liệu, mà bảng có trigger sẽ báo lỗi số 334 – em tắt mệnh đề
này. Thứ hai, trigger ghi nhật ký cần biết ai đang thao tác, nên mỗi lần mở kết nối, ứng dụng đặt
mã nhân viên vào phiên làm việc của SQL Server; nếu không làm vậy, nhật ký sẽ ghi người dùng là
trống.

Về **bảo mật**, có bốn điểm. Mật khẩu được băm bằng PasswordHasher, không lưu văn bản thường và
không ghi vào log. Đăng nhập dùng cookie, thông tin nhân viên và vai trò lấy từ **claim** của phiên
đăng nhập, không lấy từ dữ liệu biểu mẫu gửi lên. Phân quyền được kiểm tra ở server bằng thuộc tính
Authorize theo vai trò – ẩn nút trên giao diện chỉ là phụ. Và mọi biểu mẫu gửi đi đều có mã chống
giả mạo yêu cầu, còn Razor tự động mã hóa nội dung nên chống được tấn công chèn mã.

Về **giao diện**, thanh điều hướng bên trái thay đổi theo vai trò; thanh phía trên có tìm kiếm
nhanh và chuông thông báo; màu sắc khai báo một lần bằng biến CSS nên có cả **giao diện sáng và
tối**; hệ thống **song ngữ Việt – Anh** bằng file tài nguyên, mặc định tiếng Việt; và giao diện
đáp ứng ba mức màn hình, trên điện thoại bảng dữ liệu chuyển thành dạng thẻ để nhân viên vẫn thao
tác được khi đi công tác.

Cuối cùng, về **triển khai**: chỉ cần một lệnh docker compose là dựng được ba thành phần gồm máy
chủ SQL Server, dịch vụ nạp dữ liệu một lần, và ứng dụng web. Chạy được trên máy khác mà không cần
cài SQL Server.

[Chuyển sang màn hình ứng dụng]

---

## SLIDE 8 — Demo (13:00 – 14:20)

[Ứng dụng đã chạy sẵn. Nếu không demo được, dùng ảnh chụp và nói y nguyên các bước]

Em xin demo sáu thao tác ngắn, mỗi thao tác ứng với một phần vừa trình bày.

Một: em đăng nhập bằng tài khoản **kinh doanh**. Các bạn thấy menu bên trái chỉ có khách hàng, hợp
đồng và liên hệ – **không có phần quản trị**. Nếu đăng nhập bằng tài khoản **quản lý** thì có thêm
quản trị nhân viên, tài khoản, sản phẩm và nhật ký. Đây là phân quyền theo vai trò.

Hai: em mở danh sách khách hàng, lọc theo hạng khách và nhân viên phụ trách, rồi chuyển trang.
Việc lọc, sắp xếp và phân trang đều do thủ tục trong cơ sở dữ liệu làm.

Ba: em tạo một hợp đồng có hai dòng sản phẩm. Sau khi lưu, các bạn thấy **tổng tiền tự hiện ra**
và **hạng khách hàng tự đổi** – em không nhập cả hai giá trị đó.

Bốn: em thử xóa một khách hàng còn hợp đồng. Hệ thống chặn và hiện thông báo bằng tiếng Việt:
khách hàng còn hợp đồng nên không thể xóa.

Năm: em mở trang **nhật ký hệ thống** – thấy đúng dòng vừa thao tác, đúng tên nhân viên và đúng
thời điểm. Đây là bằng chứng trigger và phần đặt mã nhân viên vào phiên làm việc hoạt động đúng.

Sáu: em đổi ngôn ngữ sang tiếng Anh và bật giao diện tối, để thấy phần song ngữ và giao diện dùng
chung.

[Quay lại slide]

---

## SLIDE 9 — Kết quả, hạn chế, hướng phát triển (14:20 – 15:00)

Về **kết quả**, đề tài đã hoàn thành: cơ sở dữ liệu **mười bốn quan hệ** đạt chuẩn hóa, với chín
khung nhìn, mười hai thủ tục, bốn hàm, chín trigger và mười lăm mã lỗi nghiệp vụ; ứng dụng web ba
vai trò, song ngữ, giao diện sáng tối và chạy bằng Docker; và đã được kiểm thử trên **SQL Server
thật** với một cơ sở dữ liệu kiểm thử riêng, không dùng cơ sở dữ liệu giả lập.

Về **hạn chế**: hệ thống mới phục vụ một chi nhánh; chưa tích hợp tổng đài, Zalo hay email để tự
động ghi nhận tương tác; và chưa có phần kế toán, hóa đơn, thanh toán – vì nằm ngoài phạm vi đã
xác định.

Về **hướng phát triển**: bổ sung thông báo chủ động khi hợp đồng sắp hết hạn và phản hồi quá hạn;
xây dựng báo cáo xu hướng nhiều năm và dự báo doanh thu; và thêm nhật ký đọc dữ liệu cùng cơ chế
sao lưu, phục hồi tự động.

Bài học lớn nhất em rút ra: **thiết kế kỹ ngay từ đầu và đặt luật nghiệp vụ ở nơi dữ liệu sống
giúp giảm rất nhiều công sửa lỗi về sau.**

Phần trình bày của em đến đây là hết. Em xin cảm ơn thầy, cô và các bạn đã lắng nghe, và sẵn sàng
nhận câu hỏi.

---

## Bảng canh thời gian (in ra để trên bàn)

| Mốc | Slide | Nếu chậm thì cắt ở đâu |
|---|---|---|
| 0:45 | Bìa xong | – |
| 2:00 | Đặt vấn đề xong | Bỏ câu "ba là dữ liệu bị nhập trùng" |
| 3:15 | Phạm vi, vai trò xong | Bỏ phần ngoài phạm vi, chỉ nói một câu |
| 5:00 | Phân tích xong | **Cắt mạnh**: chỉ nói DFD một câu, dành thời gian cho CSDL |
| 8:30 | CSDL xong | Rút ví dụ ràng buộc từ 4 xuống 2 |
| 11:00 | Trigger/thủ tục xong | Rút khung nhìn, giữ 3 trigger |
| 13:00 | Ứng dụng web xong | Bỏ đoạn Docker nếu hết giờ |
| 14:20 | Demo xong | Demo 4 bước: bỏ bước 2 và bước 6 |
| 15:00 | Kết luận xong | Luôn giữ phần này |

## Những câu phải nói đúng, không được nói sai

- "**Mười bốn** bảng", không phải 37.
- "Chín khung nhìn, mười hai thủ tục, bốn hàm, chín trigger, mười lăm mã lỗi."
- "Hai **trigger** tự tính tổng tiền và xếp hạng khách" – không phải ứng dụng tính.
- "Entity Framework **database-first**, không dùng migration."
- "Ứng dụng kết nối bằng tài khoản quyền tối thiểu, **không dùng tài khoản quản trị tối cao**."
- "Kiểm thử trên **SQL Server thật**, không dùng cơ sở dữ liệu giả lập."
