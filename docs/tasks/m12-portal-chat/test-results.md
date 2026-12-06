# M12 - Kết quả kiểm thử

Ngày chạy: 2026-12-01 → 2026-12-02. SQL Server Express `localhost\SQLEXPRESS`; DB dev
`CustomerCareDB`, DB kiểm thử riêng `CustomerCareDB_ChatTest` (dựng lại từ `01`, `02`, `03`, `06`);
app `http://localhost:5199` (build mới, chạy `dotnet run`).
Cách kiểm: `sqlcmd` cho phần CSDL, trình duyệt trong app cho phần giao diện (đăng nhập bằng các tài
khoản demo, đọc DOM sau mỗi thao tác), đối chiếu chéo với `sqlcmd`.

## 0. Build / test

| Bước | Kết quả |
|---|---|
| `dotnet build src/CcmWeb/CcmWeb.csproj` | PASS - 0 error |
| `dotnet test tests/CcmWeb.Tests` | PASS - 222/222 |
| `dotnet build` + chạy lại sau mỗi lần sửa | PASS - app khởi động, job `sp_RunChatJobs` chạy lúc start-up (thấy trong log) |

## 1. Tiêu chí nghiệm thu

| # | Trường hợp | Kết quả | Bằng chứng |
|---|---|---|---|
| T01 | Khách **có** `OwnerEmployeeID` gửi tin đầu tiên | PASS | `abc` gửi từ `/portal/chat` → `CONVERSATION` 1: `Status=Waiting`, `AssignedEmployeeID=1` (owner), `LastCustomerMessageTime` có giá trị; hộp thư hiện ở tab "Chờ trả lời 1" |
| T02 | Khách **không** có owner gửi tin | PASS | Smoke test trên `CustomerCareDB_ChatTest`: `AssignedEmployeeID` NULL, hội thoại nằm trong tab chờ |
| T03 | Nhân viên A trả lời hội thoại chưa ai nhận | PASS | `mary` trả lời hội thoại 1 → `Open`, `AssignedEmployeeID=2`, `FirstResponseTime=2026-12-01 21:57:57`; nhãn đổi sang "Đang chờ khách trả lời" |
| T04 | Nhân viên B trả lời hội thoại A đã nhận | PASS | Smoke test: lỗi 50053, `AssignedEmployeeID` không đổi. Trên UI `kevin` mở hội thoại của `mary`: chỉ đọc, câu "Hội thoại đã có người phụ trách..." |
| T05 | Hai lần gọi `sp_SendStaffMessage` đồng thời | **NOT RUN** | Chưa dựng được hai phiên chạy song song đúng thời điểm; sẽ bổ sung khi có công cụ |
| T06 | Gửi tin vào hội thoại `Closed` | PASS | Trigger `trg_Message_Validate` ném 50051; `MESSAGE` không tăng. UI: đóng hội thoại 3 xong, trang đổi sang "Đã đóng" và không còn form trả lời |
| T07 | Khách B gửi tin vào hội thoại của khách A (`@CustomerID` sai) | PASS | Smoke test: lỗi 50055 |
| T08 | Job: hội thoại chờ 5 giờ | PASS | Lùi `LastCustomerMessageTime` 5 giờ rồi `EXEC dbo.sp_RunChatJobs` → `EscalationLevel=1`, `IsSlaBreached=1`; hộp thư hiện nhãn "Quá hạn phản hồi" |
| T09 | Job: hội thoại chờ 10 giờ | PASS | Lùi 9 giờ, **một lần chạy** → `EscalationLevel=2` (không cần chạy lần hai); nhãn "Leo thang cấp 2"; kết quả job: `EscalatedLevel1=1, EscalatedLevel2=1, AutoClosed=0` |
| T10 | Job: hội thoại 14 ngày không tin nhắn | PASS | Smoke test: `Closed` + `ClosedTime` |
| T11 | Khách gửi lại sau khi hội thoại cũ đóng | PASS | Đóng hội thoại 3 → khách 3 gửi tin mới → tạo `CONVERSATION` 4 (`Waiting`), hội thoại 3 vẫn `Closed`; unique index không chặn |
| T12 | Manager gán hội thoại cho nhân viên khác | PASS | `john` gán hội thoại 1 cho Hoàng Văn Phúc, hội thoại 2 cho Lê Minh Đức: `AssignedEmployeeID` đổi, trang hiện "Người nhận hội thoại" mới. Toast: HTML trả về có `data-toast-message="Đã giao hội thoại."` |
| T13 | UI: `abc` gửi `<script>alert(1)</script>` | PASS | Hiện nguyên văn cả khi render lẫn khi polling; `document.querySelectorAll('[data-chat-list] script').length = 0`; thêm `<img src=x onerror=alert(2)>` → `img = 0`, không có hộp thoại alert |
| T14 | UI: nhân viên khác mở hội thoại của `mary` | PASS | `kevin` mở `/inbox/1`: đọc được 2 bong bóng, không có form trả lời, không nút đóng, không ô gán. Hội thoại `Closed` của người khác → 404 (`/inbox/2` khi đăng nhập `kevin`) |
| T15 | UI: polling | PASS | Khung chat: tin mới của khách hiện sau ~12 giây, không tải lại trang. Hộp thư: hai con số tab đổi 1 → 2 sau ~20 giây; bảng **không** tự tải lại (vẫn 1 dòng) đúng thiết kế; tab ẩn thì dừng |
| T16 | UI: vai trò `Customer` mở `/inbox` | PASS | Đăng nhập `abc`, mở `/inbox` → chuyển về `/portal` (không vào được hộp thư) |
| T17 | Build/test + resource key VI+EN | PASS | Build 0 error, test 222/222 (có test đối chiếu key VI/EN) |
| T18 | Thu nhỏ cửa sổ tới cỡ điện thoại | **NOT RUN** | Công cụ trình duyệt trong app không đổi được viewport; chỉ kiểm bằng CSS đọc mã, chưa nhìn thật |

## 2. Lỗi phát hiện trong vòng kiểm thử (đã sửa)

| # | Lỗi | Cách sửa |
|---|---|---|
| B01 | Key `Chat_Assigned` bị khai **hai lần** (nhãn "Người nhận hội thoại" và câu "Đã giao hội thoại.") → toast giao việc hiện sai chữ | Đổi key của toast thành `Chat_AssignDone` (VI + EN) và cập nhật `InboxController` |
| B02 | `CanClose` cho phép người lạ đóng hội thoại đã có phản hồi đầu tiên (lệch với `sp_CloseConversation`) | Sửa `ChatService.CanClose` và proc: trước phản hồi đầu tiên ai cũng đóng được, sau đó chỉ người nhận hoặc Manager |
| B03 | Nhãn "Người nhận hội thoại" hiện "Chưa có ai nhận" khi Manager vừa gán nhưng khách chưa được trả lời | Bỏ nhánh suy diễn theo `FirstResponseTime`, hiện đúng `AssignedName` |
| B04 | `ChatService.CanRead` chặn nhầm hội thoại `Open` của đồng nghiệp (yêu cầu: đọc được, chỉ đọc) | Cho phép đọc mọi hội thoại chưa đóng; `Closed` chỉ của chính mình, Manager đọc tất cả |
| B05 | Chuông không hiện việc vừa giao cho chính người xem | `GetSummaryAsync` nhận thêm `employeeId`; nhóm "Tin nhắn chờ trả lời" gồm hội thoại đang chờ mà đã giao cho chính người xem |

## 3. Chưa kiểm

- T05 (hai phiên đồng thời) và T18 (responsive thật trên điện thoại).
- Chưa chụp ảnh màn hình; bố cục mới chỉ kiểm bằng DOM và mắt thường trên trang đang chạy.
- Bản EN của các trang mới: mới được test key đối chiếu, chưa bật EN để đọc câu.

## 4. Dữ liệu dev đã sinh

Hội thoại 1 (khách ABC, gán lần lượt cho mary → Hoàng Văn Phúc → Vũ Thị Lan), hội thoại 2
(khách XYZ, đã đóng), hội thoại 3 (khách Nguyễn Thị Thu, đã đóng), hội thoại 4 (khách Nguyễn Thị
Thu, đang chờ), cùng vài tin nhắn chứa chuỗi XSS thử nghiệm. Có thể xoá bằng
`DELETE FROM dbo.CONVERSATION` (xoá dây chuyền sang `MESSAGE`) khi không cần nữa.
