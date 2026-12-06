# M12 - Kế hoạch triển khai

Theo `requirements.md`. Thứ tự: **SQL -> scaffold -> Service -> Controller -> View/JS -> Resource ->
kiểm thử**. Mỗi bước xong mới sang bước sau; không sửa nguồn trong lúc chạy vòng kiểm thử.

## Bước 0 - Chuẩn bị

- Chạy `database/01` -> `05` trên `CustomerCareDB_Test` (bản sao, không sửa file gốc) để có DB kiểm
  thử sạch; DB dev `CustomerCareDB` dùng để chạy app.
- Đọc lại `docs/design.md` mục 2, 3.2, 3.4 trước khi viết `.cshtml`.

## Bước 1 - SQL: `database/06_PortalChat.sql`

Bảng: `CONVERSATION`, `MESSAGE`, `CHAT_POLICY` + dữ liệu 1 dòng policy.
View: `vw_ConversationInbox`.
Thủ tục: `sp_SendCustomerMessage`, `sp_SendStaffMessage`, `sp_StartConversationByStaff`,
`sp_AssignConversation`, `sp_CloseConversation`, `sp_RunChatJobs`.
Trigger: `trg_Message_Validate` (AFTER INSERT on `MESSAGE`: chặn hội thoại đã đóng/không `Open|Waiting`,
chặn `SenderCustomerID` khác khách của hội thoại; cập nhật `LastMessageTime` /
`LastCustomerMessageTime` của hội thoại).

Mã lỗi mới (**50050-50059**, 50001-50031 đã dùng ở file 02, 50032-50039 file care enhancement):

| Mã | Nghĩa |
|---|---|
| 50050 | Không tìm thấy hội thoại |
| 50051 | Hội thoại đã đóng, không gửi được |
| 50052 | Hội thoại đã có người phụ trách |
| 50053 | Bạn không phải người phụ trách hội thoại này |
| 50054 | Nội dung tin nhắn rỗng hoặc quá dài |
| 50055 | Khách không hợp lệ cho hội thoại này |

Chi tiết viết đúng kỹ thuật đã dùng ở file 02: `CREATE OR ALTER`, tham số hoá, `SET NOCOUNT ON`,
transaction ở `sp_SendStaffMessage` (nhận việc + ghi tin + tính `FirstResponseTime` phải cùng một
transaction), `sp_RunDaily...` kiểu job dùng `GO` cuối mỗi đơn vị.

Cấp quyền: `role_Sales`, `role_Support` được `SELECT/INSERT` trên `CONVERSATION`/`MESSAGE`, `SELECT`
trên `CHAT_POLICY` + `vw_ConversationInbox`, `EXECUTE` các thủ tục; `role_Manager` đã có sẵn qua
`GRANT ... ON SCHEMA::dbo`.

`sp_RunChatJobs` gọi từ đâu: mở rộng `ContractExpiryService` (đang chạy `sp_ExpireContracts` mỗi
ngày) thành chạy thêm `sp_RunChatJobs`, hoặc thêm một `BackgroundService` riêng chạy mỗi 15 phút.
Chọn **timer riêng 15 phút** vì leo thang 4 giờ mà chờ 24 giờ thì vô nghĩa.

## Bước 2 - Scaffold lại model

```powershell
dotnet ef dbcontext scaffold "Name=ConnectionStrings:DefaultConnection" Microsoft.EntityFrameworkCore.SqlServer `
  --project src/CcmWeb --context ApplicationDbContext --context-dir Models/EF `
  --output-dir Models/Entities --no-onconfiguring --force
```

Sau khi scaffold, thêm vào `ApplicationDbContext.Custom.cs`:

```csharp
// MESSAGE has a validation trigger, so EF must not use OUTPUT (error 334).
modelBuilder.Entity<Message>().ToTable(tb => tb.UseSqlOutputClause(false));
```

Đọc tên entity/`DbSet` thực tế trước khi viết Service (bảng số nhiều: `Conversations`, `Messages`,
`VwConversationInboxes`).

## Bước 3 - Dịch lỗi và Service

| Tệp | Nội dung |
|---|---|
| `src/CcmWeb/Helpers/Utils.cs` | Nới khoảng `>= 50050 and <= 50059 => ProcedureErrorKey(number)` + 6 nhánh mới |
| `src/CcmWeb/Services/IChatService.cs` | Khai báo 6 phương thức |
| `src/CcmWeb/Services/ChatService.cs` | Gọi `sp_SendCustomerMessage`, `sp_SendStaffMessage`, `sp_AssignConversation`, `sp_CloseConversation`; đọc `vw_ConversationInbox` cho danh sách; đọc `MESSAGE` cho khung chat (lọc `MessageID > afterId`, tối đa 200 tin); `AsNoTracking`, không trả entity tracked, không trả `IQueryable` |
| `src/CcmWeb/Models/ViewModels/ChatViewModels.cs` | `InboxRow`, `InboxViewModel` (tab, từ khoá, 2 danh sách), `ConversationViewModel` (thông tin khách, tin nhắn, trạng thái, quyền), `ChatMessageRow`, `ChatPollResult` |
| `src/CcmWeb/Services/NotificationService.cs` | Thêm nhóm "Tin nhắn chờ" đọc `vw_ConversationInbox` (Sales/Support/Manager), theo đúng khuôn `LoadGroupAsync` + try/catch riêng |
| `src/CcmWeb/Models/ViewModels/NotificationSummaryViewModel.cs` | Thêm trường nhóm chat |

## Bước 4 - Controller

| Tệp | Nội dung |
|---|---|
| `src/CcmWeb/Controllers/InboxController.cs` | `[Authorize(Roles = "Manager,Sales,Support")]`; `GET /inbox`, `GET /inbox/{id}`, `POST /inbox/{id}/send`, `POST /inbox/{id}/close`, `POST /inbox/{id}/assign`, `GET /inbox/{id}/messages?afterId=` (JSON cho polling), `GET /inbox/poll` (danh sách) |
| `src/CcmWeb/Controllers/PortalController.cs` | `[Authorize(Roles = "Customer")]`; `GET /portal/chat`, `POST /portal/chat/send`, `GET /portal/chat/messages?afterId=` |

Controller mỏng: kiểm quyền, `ModelState`, lấy `employeeID`/`customerID` từ claim, gọi Service, trả
View/JSON. Lỗi nghiệp vụ -> key resource, hiện cạnh ô nhập hoặc toast, **giữ nội dung đã gõ**.

## Bước 5 - View, partial và JS

| Tệp | Nội dung |
|---|---|
| `Views/Inbox/Index.cshtml` | Header + tab + `_InboxFilter` + `_InboxTable` |
| `Views/Inbox/_InboxFilter.cshtml`, `_InboxTable.cshtml`, `_InboxRow.cshtml`, `_EmptyState.cshtml` | danh sách |
| `Views/Inbox/Conversation.cshtml` | Header + `_ConversationPanel` + form |
| `Views/Inbox/_ConversationPanel.cshtml`, `_MessageList.cshtml`, `_MessageBubble.cshtml`, `_ReplyForm.cshtml` | khung chat |
| `Views/Portal/Chat.cshtml` + `Views/Portal/_PortalChatPanel.cshtml`, `_PortalMessageList.cshtml` | phía khách |
| `wwwroot/js/chat.js` | polling: `setInterval` 12s/20s, `fetch`, dừng khi tab ẩn (`document.hidden`) hoặc rời trang; cuộn xuống tin mới; nút gửi khoá khi đang gửi |
| `wwwroot/css/site.css` | bong bóng tin nhắn, danh sách hội thoại, badge cấp leo thang - dùng biến CSS, không màu hard-code |

Quy ước giao diện: chữ qua resource key; trạng thái dùng **chữ + màu** (không chỉ màu); POST bằng
`fetch` phải gửi header `RequestVerificationToken`; nội dung tin nhắn luôn qua `@` (encode), không
`Html.Raw`; không dùng `alert()`/`confirm()` (dùng `_ConfirmDialog` khi đóng hội thoại).

## Bước 6 - Resource

`Resources/SharedResource.resx` + `SharedResource.en.resx`: nhóm `Chat_*` (tiêu đề, tab, cột, trạng
thái Waiting/Open/Closed, cấp leo thang, nút nhận/đóng/gán, câu rỗng, nhãn chuông) và `Error_Chat*`
cho 6 mã lỗi. VI + EN cùng lúc, không viết chuỗi tiếng Việt thẳng trong `.cshtml`.

## Bước 7 - Kiểm thử (SQL Server thật, `CustomerCareDB_Test`)

| Mã | Trường hợp | Kỳ vọng |
|---|---|---|
| T01 | Khách có `OwnerEmployeeID` gửi tin đầu tiên | Tạo `CONVERSATION` `Waiting`, `AssignedEmployeeID` = owner, `LastCustomerMessageTime` có |
| T02 | Khách **không** có owner gửi tin | `AssignedEmployeeID` NULL, hội thoại nằm trong tab "Chờ nhận" |
| T03 | Nhân viên A trả lời hội thoại chưa ai nhận | `Open`, nhận việc, `FirstResponseTime` ghi một lần |
| T04 | Nhân viên B trả lời hội thoại A đã nhận | Lỗi 50053, `AssignedEmployeeID` không đổi |
| T05 | Hai lần gọi `sp_SendStaffMessage` đồng thời (2 session) | Một thắng, một lỗi 50052/50053; không ghi 2 người phụ trách |
| T06 | Gửi tin vào hội thoại `Closed` | Trigger/lỗi 50051, `MESSAGE` không tăng |
| T07 | Khách B gửi tin vào hội thoại của khách A (gọi proc với `@CustomerID` sai) | Lỗi 50055 |
| T08 | Job: hội thoại chờ 5 giờ | Cấp 1, có thông báo cho người phụ trách/Manager |
| T09 | Job: hội thoại chờ 10 giờ | **Một lần chạy** -> cấp 2, không cần chạy lần hai |
| T10 | Job: hội thoại 14 ngày không tin nhắn | `Closed` + `ClosedTime` |
| T11 | Khách gửi lại sau khi hội thoại cũ đóng | Tạo hội thoại **mới**, unique index không chặn |
| T12 | Manager gán hội thoại cho nhân viên khác | Đổi `AssignedEmployeeID`, có thông báo cho người mới |
| T13 | UI: `abc` gửi `<script>alert(1)</script>` | Hiện nguyên văn ở cả `/portal/chat` và `/inbox/{id}` |
| T14 | UI: `david` mở hội thoại của `mary` | Đọc được, không thấy ô trả lời |
| T15 | UI: polling | Tin mới hiện trong ≤ 12 giây, không tải lại cả trang; rời trang thì dừng request |
| T16 | UI: vai trò `Customer` mở `/inbox` | Bị chặn |
| T17 | Build/test | `dotnet build` 0 lỗi, `dotnet test` xanh, key VI+EN đủ |
| T18 | Thu nhỏ cửa sổ tới cỡ điện thoại | Khung chat dùng được, không tràn ngang |

Kết quả ghi vào `docs/tasks/m12-portal-chat/test-results.md` theo khuôn của `ccm-workflow`.

## Rủi ro và cách xử lý

- **Polling và tải DB**: mỗi request chỉ đọc tin có `MessageID > @afterId` (có index), danh sách lấy
  từ view có index; chỉ chạy khi tab đang hiện.
- **`trg_Message_Validate` cập nhật `CONVERSATION`** nên `MESSAGE` bắt buộc `UseSqlOutputClause(false)`.
  Nếu quên: `SaveChanges` lỗi 334.
- **Scaffold `--force`** ghi đè `Models/Entities` và `Models/EF`; mọi tuỳ biến phải nằm trong
  `ApplicationDbContext.Custom.cs` (đã có sẵn `OnModelCreatingPartial`).
- **`init.sh` chỉ chạy khi DB chưa tồn tại**: DB đang có thì phải chạy file 06 bằng tay, sau đó ghi
  chú trong README. Nếu nhận file care enhancement, đổi số file chat thành `07_`.
- **Đụng chạm ngoài phạm vi**: nếu thấy cần sửa `ContextExpiryService`/`NotificationService` quá nhiều
  thì dừng lại báo, không tự mở rộng.
