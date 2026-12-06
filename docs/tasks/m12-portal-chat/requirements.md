# M12 - Kênh chat giữa khách (portal) và nhân viên

Trạng thái: **đã duyệt và đã triển khai** (kết quả kiểm thử: test-results.md). Hướng đã chốt với chủ dự án (2026-12-01): chat **trong app**, dùng
**polling** (không thêm thư viện realtime), nhân viên dùng **hộp thư chung + tự nhận việc**
(auto-claim), có **leo thang** khi không ai trả lời.

## 0. Bối cảnh

Portal khách đã có đăng nhập, hợp đồng, yêu cầu dịch vụ, phản hồi, lịch sử chăm sóc (M09-M11).
Nhân viên đã có chuông tổng hợp. Còn thiếu một kênh trao đổi **hai chiều**: hiện khách muốn hỏi một
câu nhỏ cũng phải tạo "yêu cầu dịch vụ", còn nhân viên muốn chủ động hỏi thăm thì chỉ ghi được
`CONTACT` một chiều.

**Không tích hợp Zalo OA.** Lý do: cần OA doanh nghiệp + app được duyệt + webhook HTTPS công khai,
không demo offline được, và toàn bộ nội dung/luật xử lý nằm ngoài CSDL - trái với nguyên tắc "DB
giữ nghiệp vụ" của đồ án. Zalo chỉ nêu ở mục "hướng phát triển".

## 1. Mục tiêu

1. Khách gửi tin từ portal, nhân viên trả lời ngay trong app; cả hai thấy cùng một hội thoại.
2. **Không hội thoại nào bị bỏ quên**: có hộp thư chung cho người chưa nhận, có job đếm giờ và leo
   thang lên Manager.
3. Thời gian phản hồi đầu tiên được tính **trong CSDL** (`FirstResponseTime`), để sau này cộng vào
   báo cáo chăm sóc mà không phải sửa lại dữ liệu.

## 2. Phạm vi

| Loại | Đối tượng |
|---|---|
| Bảng mới | `CONVERSATION`, `MESSAGE`, `CHAT_POLICY` |
| View mới | `vw_ConversationInbox` |
| Thủ tục mới | `sp_SendCustomerMessage`, `sp_SendStaffMessage`, `sp_StartConversationByStaff`, `sp_AssignConversation`, `sp_CloseConversation`, `sp_RunChatJobs` |
| Trigger mới | `trg_Message_Validate` (chặn gửi vào hội thoại đã đóng / sai khách) |
| Màn hình khách | `/portal/chat` |
| Màn hình nhân viên | `/inbox` (hộp thư), `/inbox/{id}` (khung chat) |
| Chuông | Thêm nhóm "Tin nhắn chờ trả lời" cho Sales/Support/Manager |

Không có bảng thông báo riêng: chuông của app hiện **tính ra từ dữ liệu** (`NotificationService`),
chat đi theo đúng cách đó.

## 3. Dữ liệu

### 3.1 `CONVERSATION`

| Cột | Kiểu | Ghi chú |
|---|---|---|
| `ConversationID` | INT IDENTITY | PK |
| `CustomerID` | INT NOT NULL | FK `CUSTOMER` |
| `AssignedEmployeeID` | INT NULL | người phụ trách; NULL = chưa ai nhận |
| `Status` | NVARCHAR(10) | `Waiting` (chưa có nhân viên trả lời) / `Open` / `Closed` |
| `OpenedTime` | DATETIME2(0) | mặc định `SYSDATETIME()` |
| `LastMessageTime` | DATETIME2(0) NULL | tin cuối, bất kỳ ai |
| `LastCustomerMessageTime` | DATETIME2(0) NULL | tin cuối **của khách** - mốc tính SLA |
| `FirstResponseTime` | DATETIME2(0) NULL | lúc nhân viên trả lời lần đầu |
| `EscalationLevel` | TINYINT | 0 / 1 / 2 |
| `ClosedTime` | DATETIME2(0) NULL | |
| `ClosedByEmployeeID` | INT NULL | FK `EMPLOYEE` |

Ràng buộc:
- `Status IN ('Waiting','Open','Closed')`.
- `Open`/`Closed` thì `AssignedEmployeeID IS NOT NULL`; `Closed` thì `ClosedTime IS NOT NULL`.
- `FirstResponseTime` chỉ có khi `Status <> 'Waiting'`.
- **Mỗi khách tối đa một hội thoại đang mở**: unique index lọc `WHERE Status IN ('Waiting','Open')`.

### 3.2 `MESSAGE`

| Cột | Kiểu | Ghi chú |
|---|---|---|
| `MessageID` | BIGINT IDENTITY | PK |
| `ConversationID` | INT NOT NULL | FK, `ON DELETE CASCADE` |
| `SenderType` | NVARCHAR(10) | `Customer` / `Employee` / `System` |
| `SenderCustomerID` | INT NULL | FK, chỉ khi `SenderType = 'Customer'` |
| `SenderEmployeeID` | INT NULL | FK, chỉ khi `SenderType = 'Employee'` |
| `Body` | NVARCHAR(2000) NOT NULL | đã trim, không rỗng |
| `SentTime` | DATETIME2(0) | mặc định `SYSDATETIME()` |
| `ReadTime` | DATETIME2(0) NULL | phía bên kia đã đọc |

### 3.3 `CHAT_POLICY` (một dòng)

| Cột | Kiểu | Giá trị |
|---|---|---|
| `PolicyID` | TINYINT PK | luôn = 1 |
| `FirstResponseHours` | INT | 4 (quá mốc này: leo thang cấp 1) |
| `EscalateHours` | INT | 8 (quá mốc này: leo thang cấp 2) |

`CHECK (FirstResponseHours BETWEEN 1 AND 72 AND EscalateHours > FirstResponseHours)`.

Bảng riêng chứ không dùng `SETTINGS`, vì `CHK_Settings_Value` hiện chỉ cho 3 khoá cố định; cũng
không phụ thuộc `SLA_POLICY` (đang nằm trong file care enhancement chưa nhận).

### 3.4 `vw_ConversationInbox`

Trả về: hội thoại + tên khách, hạng khách, tên người phụ trách khách, tên nhân viên đang nhận, nội
dung tin cuối (cắt 80 ký tự), giờ chờ (`DATEDIFF(MINUTE, LastCustomerMessageTime, now)`),
`IsSlaBreached`, `EscalationLevel`, `Status`. Dùng chung cho cả danh sách hộp thư và chuông, để app
không viết lại phép tính "chờ bao lâu".

## 4. Quy tắc nghiệp vụ

1. **Một hội thoại mở mỗi khách.** Khách gửi tin khi chưa có hội thoại mở -> tạo mới; nếu đã có ->
   ghi thêm tin vào hội thoại đó.
2. **Gán sẵn người phụ trách khách.** Khi tạo hội thoại, nếu `CUSTOMER.OwnerEmployeeID` có giá trị
   thì điền vào `AssignedEmployeeID` (khách vẫn ở trạng thái `Waiting` cho tới khi có người trả lời).
3. **Tự nhận việc.** Nhân viên nào gửi tin đầu tiên vào hội thoại chưa có người nhận thì trở thành
   người phụ trách. Hai nhân viên bấm cùng lúc: người sau nhận lỗi "hội thoại đã có người nhận",
   không ghi đè (cập nhật có điều kiện trong transaction).
4. **Giờ phản hồi đầu tiên** = thời điểm tin **đầu tiên của nhân viên**, ghi đúng một lần.
5. **SLA tính từ tin cuối của khách**, không phải từ lúc có người nhận. Không ai trả lời 4 giờ ->
   cấp 1; 8 giờ -> cấp 2. **Một lần chạy job phải leo đúng cấp đạt được** (hội thoại chờ 10 giờ
   vào thẳng cấp 2, không cần chạy hai ngày).
6. **Ai nhận cũng được, nhưng chỉ một người.** Chỉ người phụ trách hoặc Manager được trả lời hội
   thoại đã có người nhận; người khác chỉ xem.
7. **Đóng hội thoại**: chỉ người phụ trách hoặc Manager; phải có `ClosedTime`. Đóng rồi thì không
   gửi được nữa (trigger chặn), khách gửi lại sẽ mở **hội thoại mới**.
8. **Tự đóng sau 14 ngày** không có tin nhắn nào (job), để hộp thư không phình.
9. **Không xoá** hội thoại/tin nhắn. Không sửa nội dung tin đã gửi.
10. **Liên kết nghiệp vụ**: hội thoại chỉ gắn khách, chưa tạo `CARE`/`FEEDBACK` tự động (xem mục 7).
11. **Bảo mật**: `customerID`/`employeeID` luôn lấy từ claim, không nhận từ URL hay form; nội dung
    tin nhắn encode khi hiển thị, không `Html.Raw`.
12. **Mọi chữ trên màn hình qua resource key**, VI + EN cùng lúc; giờ theo `HH:mm`, ngày `dd/MM/yyyy`.

## 5. Màn hình và phân quyền

| Màn hình | Vai trò | Nội dung |
|---|---|---|
| `/portal/chat` | Customer | Khung chat với nhân viên; trạng thái "Đang chờ nhân viên phản hồi"; ô nhập + nút gửi |
| `/inbox` | Manager, Sales, Support | Hai tab: **Chờ nhận** (`Waiting`) và **Của tôi** (`Open` + `AssignedEmployeeID` = mình); tìm theo tên/SĐT khách; cột chờ, badge quá hạn, badge cấp leo thang |
| `/inbox/{id}` | Manager, Sales, Support | Danh sách tin (mới nhất dưới), ô trả lời, nút **Nhận & trả lời**, **Đóng hội thoại**, **Gán cho…** (chỉ Manager) |

- Manager thấy mọi hội thoại kể cả `Closed`; Sales/Support chỉ thấy `Closed` của chính mình.
- Sales/Support mở hội thoại `Open` của người khác: chỉ đọc.
- Cập nhật bằng polling: khung chat 12 giây/lần (chỉ lấy tin mới hơn `MessageID` cuối), hộp thư 20
  giây/lần. Rời trang thì dừng (không để tiến trình chạy mãi).

## 6. Tiêu chí nghiệm thu

- [ ] Chạy file SQL mới trên DB sạch: tạo đủ 3 bảng + 1 view + 6 thủ tục + 1 trigger, không lỗi.
- [ ] Khách `abc` gửi tin ở `/portal/chat` -> hội thoại `Waiting` xuất hiện ở tab "Chờ nhận" của
      `mary` (Sales).
- [ ] `mary` trả lời -> hội thoại thành `Open`, `AssignedEmployeeID = mary`,
      `FirstResponseTime` được ghi đúng một lần.
- [ ] `david` (Support) mở hội thoại của `mary`: đọc được, không gửi được (báo lỗi bằng tiếng Việt).
- [ ] Gửi tin vào hội thoại đã đóng: bị chặn, thông báo đúng, dữ liệu không đổi.
- [ ] Khách A không đọc/gửi được vào hội thoại của khách B (đổi số trên URL -> chặn).
- [ ] Job: hội thoại chờ quá 4 giờ -> cấp 1 và có thông báo; một hội thoại chờ 10 giờ vào thẳng
      cấp 2 **trong một lần chạy**.
- [ ] Job: hội thoại 14 ngày không tin nhắn -> tự `Closed` có `ClosedTime`.
- [ ] Chuông của Sales/Support/Manager có nhóm tin nhắn chờ, số đúng.
- [ ] Không có `Html.Raw` với nội dung tin nhắn; thử nhập `<script>alert(1)</script>` -> hiển thị
      nguyên văn, không chạy.
- [ ] `dotnet build` 0 lỗi, `dotnet test` xanh; key resource mới có đủ VI + EN.
- [ ] Giao diện đúng `docs/design.md`: tách partial, không màu hard-code, thu nhỏ còn điện thoại.

## 7. Không làm (trong module này)

- Đính kèm file/ảnh, emoji, "đang nhập…", đã đọc từng tin, chat nhóm nhiều nhân viên.
- SignalR/realtime (đã chốt polling).
- Tự sinh `CARE`/`FEEDBACK` từ nội dung chat - cần bàn riêng khi chốt file care enhancement.
- Tích hợp Zalo/Facebook/email.
- Báo cáo thời gian phản hồi theo tháng (đã có `FirstResponseTime`, báo cáo để module sau).

## 8. Điểm cần bạn chốt khi duyệt

1. **Ngưỡng SLA**: 4 giờ phản hồi / 8 giờ leo thang cấp 2 (đề xuất). Đổi số thì chỉ sửa `CHAT_POLICY`.
2. **Tự đóng sau 14 ngày**: giữ hay bỏ? (Đề xuất giữ.)
3. **Số file SQL**: đặt `database/06_PortalChat.sql`. Nếu bạn nhận file care enhancement thì nó thành
   `07_` và cần sửa `init.sh` + README.
