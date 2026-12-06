# Hiện trạng nghiệp vụ và chức năng (bản as-is)

Tài liệu này mô tả **hệ thống đang làm được gì hôm nay**, viết theo góc nhìn nghiệp vụ để đối chiếu
khi bàn thêm tính năng mới (ví dụ khuyến mãi). Mọi mục dưới đây đều đã có trong mã nguồn và CSDL
`database/01`–`06`, không phải đề xuất.

- Ngày lập: 2026-12-02
- Phạm vi: ứng dụng ASP.NET Core MVC (`src/CcmWeb`) + CSDL `CustomerCareDB`
- Tài liệu liên quan: `docs/design.md` (thiết kế), `.agents/skills/ccm-database/references/schema.md`
  (schema), `docs/tasks/m01…m12/` (yêu cầu · kế hoạch · kết quả kiểm thử từng module)

---

## 1. Bài toán hệ thống đang giải

Công ty bán **sản phẩm/dịch vụ theo hợp đồng** (không bán lẻ từng món). Hệ thống phục vụ **một vòng
đời khách hàng**:

```
Khách được ghi nhận  →  Báo giá & ký hợp đồng  →  Xuất hoá đơn, thu tiền  →  Chăm sóc định kỳ
        ↑                                                                          ↓
        └────────  Khách phản hồi / yêu cầu thêm / nhắn tin  ←──────────────────────┘
```

Hai mặt của hệ thống:

| Mặt | Người dùng | Làm gì |
|---|---|---|
| Nội bộ | Manager, Sales, Support | Quản lý khách, hợp đồng, thu tiền, chăm sóc, xử lý phản hồi, trả lời chat |
| Cổng khách hàng (`/portal`) | Tài khoản khách | Xem hợp đồng, ký/từ chối, gửi minh chứng thanh toán, gửi yêu cầu dịch vụ, gửi phản hồi, xem lịch sử chăm sóc, chat với nhân viên |

Nguyên tắc kiến trúc đang theo: **CSDL giữ nghiệp vụ** (trigger, thủ tục, view, audit log), ứng dụng
chỉ gọi vào. Vì vậy nhiều quy tắc dưới đây được ghi rõ "do CSDL giữ" — sửa ở app sẽ không qua được.

---

## 2. Các chủ thể và quyền

| Chủ thể | Đăng nhập bằng | Được làm |
|---|---|---|
| **Manager** (Quản lý) | `ACCOUNT` (nhân viên) | Toàn bộ: khách, hợp đồng, chăm sóc, phản hồi, yêu cầu dịch vụ, báo cáo, cấu hình hệ thống, quản trị tài khoản/nhân viên/sản phẩm, xem audit log, giao việc chat cho người khác |
| **Sales** (Kinh doanh) | `ACCOUNT` | Khách (thêm/sửa), hợp đồng (tạo/gửi/gia hạn/huỷ), liên hệ, chăm sóc (chỉ xem), yêu cầu dịch vụ, báo cáo doanh thu, hộp thư chat |
| **Support** (Hỗ trợ) | `ACCOUNT` | Khách (chỉ xem), liên hệ, chăm sóc (thêm), phản hồi, yêu cầu dịch vụ, báo cáo chăm sóc, hộp thư chat |
| **Customer** (Khách) | `CUSTOMER_ACCOUNT` | Chỉ cổng `/portal` của chính mình; **không** vào được bất kỳ trang nội bộ nào (kể cả `/inbox`) |

Ghi chú: `EMPLOYEE.Position` (`Manager`/`Staff`) là cấp bậc trong phòng ban, **khác** với
`ACCOUNT.Role` (quyết định mở được trang nào). Tài khoản khách bị khoá/mở bằng
`sp_SetCustomerAccountStatus`, duyệt bằng `sp_ApproveCustomerAccount`.

---

## 3. Chức năng theo nhóm nghiệp vụ

### 3.1. Đăng nhập, phân quyền, cá nhân

| Chức năng | Đường dẫn | Ghi chú nghiệp vụ |
|---|---|---|
| Đăng nhập nhân viên | `/login` | Sai mật khẩu, tài khoản bị khoá báo riêng; mật khẩu băm `PasswordHasher` |
| Đăng nhập khách | `/login` | Cùng trang, hệ thống tự nhận `CUSTOMER_ACCOUNT` và đưa vào `/portal` |
| Đổi ngôn ngữ VI/EN | `/preferences/language` | Mặc định tiếng Việt; mọi chữ trên màn hình đi qua resource key |
| Đổi giao diện sáng/tối | `/preferences/theme` | Lưu theo từng người |
| Hồ sơ, đổi mật khẩu | `/profile`, `/portal/profile` | |
| Trang chặn quyền | `/access-denied` | Vào trang không có quyền → 403, không phải 404 |

### 3.2. Khách hàng (nền của mọi thứ)

| Chức năng | Đường dẫn | Nghiệp vụ |
|---|---|---|
| Danh sách + tìm kiếm | `/customers` | Lọc theo tên/SĐT/loại/hạng/trạng thái, phân trang |
| Thêm/sửa khách | `/customers/create`, `/customers/{id}/edit` | Cá nhân có giới tính, ngày sinh; **công ty thì không**; bắt buộc ít nhất email hoặc SĐT; địa chỉ chọn Tỉnh → Phường từ danh mục nội bộ |
| Chi tiết khách | `/customers/{id}` | Tab: hợp đồng, liên hệ, chăm sóc, phản hồi, yêu cầu dịch vụ, timeline |
| Ngưng/khôi phục | `/customers/{id}/status` | Gọi `sp_SetCustomerStatus`. **Không xoá cứng khách** (trigger `trg_Customer_PreventDelete`) |
| Hạng khách (Kim cương/Bạc/…) | — | **Tự tính** từ tổng giá trị hợp đồng (`fn_CustomerTier` + `trg_Contract_UpdateTier`); app không được ghi |

### 3.3. Sản phẩm / dịch vụ

| Chức năng | Đường dẫn | Nghiệp vụ |
|---|---|---|
| Danh mục sản phẩm | `/admin/products` | Tên, loại (`Product`/`Service`), đơn giá **trước thuế**, thuế VAT %, mô tả |
| Thêm/sửa/ngừng bán | `/admin/products/create`, `/{id}/edit`, `/{id}/delete` | Xoá mềm; mọi thay đổi ghi `AUDIT_LOG` |

Đây là **bảng giá gốc**. Hợp đồng chép giá và thuế tại thời điểm ký (snapshot), nên sửa giá sau này
không làm đổi hợp đồng cũ. **Hiện chưa có khái niệm giá khuyến mãi / giảm giá.**

### 3.4. Hợp đồng và thanh toán (phần nặng nhất)

Trạng thái hợp đồng và ai được chuyển:

```
Draft ──gửi──> Sent ──khách đồng ý──> AwaitingPayment ──khách gửi minh chứng──> PaymentSubmitted
  │              │                                                                     │
  │              └──khách từ chối──> Rejected                                          ├─duyệt──> Active ──hết hạn──> Expired
  │                                                                                   └─từ chối─> AwaitingPayment
  └──huỷ──> Cancelled                                    Active ──huỷ──> Cancelled
```

| Chức năng | Đường dẫn | Nghiệp vụ / ai làm |
|---|---|---|
| Danh sách, lọc | `/contracts` | Theo khách, trạng thái, khoảng ngày |
| Tạo hợp đồng nhiều dòng | `/contracts/create` | Master–detail: chọn nhiều sản phẩm + số lượng; **tổng tiền do trigger tính**, không nhập tay |
| Chi tiết | `/contracts/{id}` | Dòng hàng, lịch sử sự kiện (`CONTRACT_EVENT`), hoá đơn, thanh toán |
| Gửi khách | `/contracts/{id}/send` | Sales/Manager |
| Khách ký / từ chối | `/portal/contracts/{id}/respond` | Chỉ khách của hợp đồng đó |
| Xuất hoá đơn | `/contracts/{id}/invoice` | `sp_IssueInvoice`, sinh số hoá đơn |
| Khách gửi minh chứng | `/portal/contracts/{id}/payment` | Chuyển khoản + ảnh biên lai; mã VietQR dựng từ BIN ngân hàng nội bộ |
| Duyệt / từ chối thanh toán | `/contracts/{id}/confirm-payment`, `/reject-payment` | Kế toán/Manager; duyệt xong hợp đồng mới `Active` |
| Gia hạn | `/contracts/{id}/renew` | `sp_RenewContract` |
| Huỷ | `/contracts/{id}/cancel` | Bắt buộc lý do; có hộp xác nhận |
| Tự hết hạn | — | `sp_ExpireContracts`: chạy lúc khởi động app và mỗi ngày (không có SQL Agent) |

Tất cả thao tác trên **chỉ đi qua thủ tục** (`sp_AddContract`, `sp_RespondContract`, `sp_IssueInvoice`,
`sp_SubmitPayment`, `sp_ConfirmPayment`, `sp_RejectPayment`, `sp_RenewContract`, `sp_CancelContract`).
Ứng dụng không `INSERT/UPDATE` thẳng vào `CONTRACT`. Lưu ý: `sp_SignContract` đã bị vô hiệu (báo lỗi
50016) vì việc ký được thay bằng luồng "khách đồng ý + duyệt thanh toán".

### 3.5. Liên hệ và chăm sóc khách hàng

| Chức năng | Đường dẫn | Nghiệp vụ |
|---|---|---|
| Lịch sử liên hệ | `/contacts` | Ghi lại một lần gọi/gặp/email: kênh, nội dung, kết quả (một chiều, nội bộ) |
| Lịch chăm sóc | `/care` | Danh sách việc chăm sóc: Quá hạn / Hôm nay / Sắp tới |
| Ghi nhận chăm sóc | `/care/create` | Loại chăm sóc lấy từ `CARE_TYPE` (Manager tự cấu hình); hẹn lần sau; **chỉ loại có `RequiresSurvey` mới được nhập điểm hài lòng** (trigger `trg_Care_ValidateSatisfaction`) |
| Khách xem lịch sử chăm sóc | `/portal/care` | Chỉ lần của chính mình; không lộ ghi chú nội bộ |
| Loại chăm sóc | `/admin/care-types` | Thêm/đổi tên/bật-tắt; loại đã dùng thì không xoá |

### 3.6. Phản hồi của khách (complaint / góp ý)

Trạng thái: `New → InProgress → Resolved → Closed`. Quá hạn xử lý thì leo thang.

| Chức năng | Đường dẫn | Nghiệp vụ |
|---|---|---|
| Danh sách + lọc | `/feedbacks` | Ưu tiên, trạng thái, người xử lý, quá hạn |
| Nhân viên ghi nhận | `/feedbacks/create` | Khi khách phản hồi qua điện thoại |
| Khách gửi trên portal | `/portal/feedbacks/create` | |
| Xử lý | `/feedbacks/{id}` | Giao việc, đổi trạng thái, ghi chú xử lý |
| Ngày hoàn tất | — | **Trigger tự điền** khi chuyển `Resolved`/`Closed`; app không ghi |
| Leo thang quá hạn | — | Hiện trên chuông/dashboard; quy mô nhỏ nên chưa có job riêng |

### 3.7. Yêu cầu dịch vụ

Trạng thái: `New → InProgress → Completed` (hoặc `Cancelled`).

| Chức năng | Đường dẫn | Nghiệp vụ |
|---|---|---|
| Khách gửi yêu cầu | `/portal/requests/create` | Chọn loại (`SERVICE_TYPE`), tiêu đề, mô tả, mức ưu tiên |
| Khách theo dõi / huỷ | `/portal/requests`, `/portal/requests/{id}` | Chỉ khi còn `New` |
| Nhân viên xử lý | `/service-requests`, `/service-requests/{id}` | Giao người, đổi trạng thái, trả lời khách (bắt buộc có người nhận trước khi `InProgress/Completed`) |

Đây là kênh "khách cần gì đó" chính thức — **mọi tính năng mới muốn khách bấm một nút để được gọi
lại thì nên tái sử dụng kênh này**, thay vì tạo bảng mới.

### 3.8. Chat hai chiều (M12, mới nhất)

| Chức năng | Đường dẫn | Nghiệp vụ |
|---|---|---|
| Khách chat | `/portal/chat` | Tự mở hội thoại khi gửi tin đầu tiên; mỗi khách chỉ 1 hội thoại mở |
| Hộp thư chung | `/inbox` | Tab "Chờ trả lời" và "Của tôi"; ai trả lời trước thì **tự nhận việc** |
| Hội thoại | `/inbox/{id}` | Trả lời, đóng, Manager giao cho người khác; người khác mở thì chỉ đọc |
| SLA | — | Quá 4 giờ chưa trả lời → cấp 1; quá 8 giờ → cấp 2 (báo Manager); 14 ngày không tin nhắn → tự đóng. Job chạy mỗi 15 phút |
| Cập nhật | — | Polling: khung chat 12 giây, đếm tab hộp thư 20 giây (không dùng SignalR) |

### 3.9. Báo cáo và bảng điều khiển

| Chức năng | Đường dẫn | Nội dung |
|---|---|---|
| Dashboard | `/` | KPI khách mới, hợp đồng hiệu lực, sắp hết hạn, phản hồi quá hạn, doanh thu năm; biểu đồ 12 tháng; top khách; việc cần làm hôm nay |
| Báo cáo doanh thu | `/reports/revenue` | Theo tháng/năm, top khách; xuất CSV |
| Báo cáo khách hàng | `/reports/customers` | Phân bố hạng, khách mới, khách ngừng; xuất CSV |
| Báo cáo chăm sóc | `/reports/care` | Số lần chăm sóc theo loại, điểm hài lòng trung bình; xuất CSV |

Số liệu đọc từ `sp_*`/`vw_*` — không tính lại bằng LINQ.

### 3.10. Quản trị hệ thống

| Chức năng | Đường dẫn | Ghi chú |
|---|---|---|
| Nhân viên & phòng ban | `/admin/employees` | Thêm/sửa, tạo và đổi tên phòng ban |
| Tài khoản | `/admin/accounts` | Tạo, sửa, đặt lại mật khẩu, khoá/mở; mỗi nhân viên một tài khoản |
| Nhật ký hệ thống | `/admin/audit-logs` | Ai đổi gì, bảng nào, giá trị cũ/mới — do trigger ghi, app chỉ đọc |
| Cấu hình hệ thống | `/settings` | Ngôn ngữ mặc định, giao diện, số dòng mỗi trang |
| Tài khoản ngân hàng công ty | `/settings/payment` | Phục vụ mã VietQR và việc đối chiếu chuyển khoản |
| Xem minh chứng thanh toán | `/payment-proofs/{id}` | Ảnh khách tải lên, chỉ nhân viên có quyền |

---

## 4. Quy tắc do CSDL giữ (ứng dụng không được làm khác)

| Quy tắc | Nơi giữ |
|---|---|
| `CONTRACT.TotalValue` luôn = tổng dòng hàng + thuế | `trg_ContractDetail_UpdateTotal` |
| `CUSTOMER.Tier` tự đổi theo tổng giá trị hợp đồng | `trg_Contract_UpdateTier`, `fn_CustomerTier` |
| `FEEDBACK.ResolvedDate` tự điền khi đóng | `trg_Feedback_FillResolvedDate` |
| Không xoá được khách còn hợp đồng / còn dữ liệu | `trg_Customer_PreventDelete` |
| Điểm hài lòng chỉ cho loại chăm sóc có khảo sát | `trg_Care_ValidateSatisfaction` |
| Mọi thay đổi hợp đồng/phản hồi/sản phẩm/nhân viên/tài khoản đều vào `AUDIT_LOG`, có tên người làm | 5 trigger audit + `sp_set_session_context` mỗi lần mở kết nối |
| Hợp đồng chỉ đổi trạng thái qua thủ tục | 9 thủ tục hợp đồng |
| Mỗi khách chỉ một hội thoại chat mở; tin nhắn vào hội thoại đã đóng bị chặn | `UX_Conversation_OpenCustomer`, `trg_Message_Validate` |
| Chat: ai trả lời trước nhận việc; sau đó chỉ người nhận hoặc Manager | `sp_SendStaffMessage`, `sp_CloseConversation` |
| Lỗi nghiệp vụ trả về mã `50xxx`, app dịch thành câu tiếng Việt/Anh | Bảng mã trong `schema.md` + `Utils.TranslateSqlError` |

### Việc tự động đang chạy

| Job | Nhịp | Làm gì |
|---|---|---|
| `sp_ExpireContracts` | Lúc khởi động + mỗi 24 giờ | Hợp đồng quá `EndDate` → `Expired` |
| `sp_RunChatJobs` | Mỗi 15 phút | Leo thang chat cấp 1/2, tự đóng hội thoại 14 ngày im lặng |

### Chuông thông báo (không có bảng thông báo — tính từ dữ liệu)

- **Nhân viên:** hợp đồng sắp hết hạn · phản hồi quá hạn · việc chăm sóc đến hạn · tin nhắn chờ trả lời · yêu cầu dịch vụ mới chưa giao.
- **Khách (portal):** hợp đồng chờ xác nhận · hợp đồng chờ thanh toán · yêu cầu dịch vụ đã được trả lời · hoá đơn sắp đến hạn.

---

## 5. Những gì hệ thống **chưa** có (để khỏi hiểu nhầm)

| Chưa có | Ghi chú |
|---|---|
| Khuyến mãi / giảm giá / bảng tin ưu đãi | Chưa có bảng, màn hình, chuông hay chỗ hiển thị nào |
| Giảm giá trên hợp đồng | `CONTRACT_DETAIL` chỉ có `UnitPrice` + `TaxRate` (giá gốc) |
| Gửi email / SMS / Zalo | Không gửi ra ngoài; chuông chỉ hiện trong app. Zalo nêu ở "hướng phát triển" |
| Cổng thanh toán online | Chỉ chuyển khoản + ảnh minh chứng, nhân viên duyệt tay |
| Tồn kho, kho hàng, nhà cung cấp | Ngoài phạm vi môn học |
| Nhiều chi nhánh | Ngoài phạm vi |
| Chat nhóm, đính kèm file, emoji, "đang nhập…" | Đã chốt cắt khỏi M12 |
| Realtime thật (SignalR/WebSocket) | Dùng polling |
| Mạng xã hội, đánh giá công khai | Chỉ phản hồi nội bộ + điểm hài lòng |

---

## 6. Chỗ cắm cho tính năng "khuyến mãi" (nếu làm)

Để anh dễ hình dung, đây là các điểm **đã có sẵn** và dùng lại được, không phải làm mới:

| Cần gì cho khuyến mãi | Đã có sẵn cái gì |
|---|---|
| Đối tượng được giảm giá | `PRODUCT_SERVICE` (sản phẩm/dịch vụ) và `CUSTOMER.Tier` (hạng khách) |
| Người tạo và quản lý ưu đãi | Vai trò Sales + màn quản trị đã có khuôn (danh sách + tạo/sửa) |
| Khách nhìn thấy ưu đãi | Portal đã có sidebar, trang chủ và chuông |
| Khách bấm "Quan tâm" | `SERVICE_REQUEST` + `sp_AssignServiceRequest` đã có; chỉ cần sinh yêu cầu loại tư vấn |
| Thông báo "đang sale" | Cơ chế chuông tính từ view — thêm một nhóm là xong, không cần bảng `NOTIFICATION` |
| Giảm giá thật trên hợp đồng | **Chưa có** — phải thêm cột vào `CONTRACT_DETAIL`, sửa `sp_AddContract` và trigger tổng tiền, ảnh hưởng báo cáo doanh thu |

Nói cách khác: **bảng tin ưu đãi** là việc nhẹ và ăn khớp; **giảm giá thật vào hợp đồng** là việc
nặng vì chạm vào tiền và báo cáo.

---

## 7. Bảng tra nhanh: chức năng ↔ ai dùng

| Nhóm chức năng | Manager | Sales | Support | Khách |
|---|---|---|---|---|
| Khách hàng | xem, thêm, sửa, ngưng | xem, thêm, sửa | chỉ xem | — |
| Hợp đồng | toàn quyền | toàn quyền | chỉ xem | ký, từ chối, gửi thanh toán |
| Hoá đơn, thanh toán | duyệt/từ chối | duyệt/từ chối | — | gửi minh chứng |
| Liên hệ | toàn quyền | thêm | toàn quyền | — |
| Chăm sóc | toàn quyền | chỉ xem | thêm | xem lịch sử của mình |
| Phản hồi | toàn quyền | — | toàn quyền | gửi, theo dõi |
| Yêu cầu dịch vụ | toàn quyền | toàn quyền | toàn quyền | gửi, theo dõi, huỷ |
| Chat | đọc tất cả, giao việc | hộp thư | hộp thư | chat của mình |
| Báo cáo | tất cả | doanh thu | chăm sóc | — |
| Quản trị hệ thống | toàn quyền | — | — | — |

---

## 8. Tài khoản demo

Mật khẩu `123456`: `john`, `susan` (Manager) · `mary`, `kevin` (Sales) · `david`, `helen`, `peter`,
`linda` (Support) · `abc`, `emily` (khách). Mỗi nhân viên đều có tài khoản để mọi việc giao cho ai
cũng mở được.
