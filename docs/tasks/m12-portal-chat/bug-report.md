# M12 - Báo cáo lỗi

Ghi theo quy trình `ccm-workflow`: triệu chứng → nguyên nhân (có bằng chứng) → cách sửa → phạm vi ảnh hưởng.
Hai lỗi dưới đây do người dùng phát hiện khi xem lại giao diện; cả hai đều là sửa nhỏ, đã sửa và kiểm tra ngay.

## B01 - Bong bóng chat cao bất thường, mỗi tin nhắn chiếm gần nửa khung

- **Trạng thái**: đã sửa trong `src/CcmWeb/wwwroot/css/site.css`, đã xem lại ở cả hai màn hình.
- **Triệu chứng**: mỗi bong bóng cao khoảng 200px dù chỉ có một dòng chữ; có khoảng trống lớn giữa dòng
  thời gian và nội dung, nhìn như tin nhắn bị "rỗng".
- **Bằng chứng**: đo trong trình duyệt tại `/inbox/1`: `.chat-bubble` cao `201.1px`, nhưng `.chat-meta`
  chỉ `16.5px` và `.chat-text` `21px`; khoảng cách giữa hai con là ~50px.
- **Nguyên nhân**: `white-space: pre-wrap` đặt trên `.chat-bubble` (khung chứa) thay vì trên
  `.chat-text`. Razor xuống dòng và thụt lề giữa hai thẻ, trình duyệt coi mỗi lần xuống dòng đó là một
  dòng trống thật, nên bong bóng cao thêm 2 dòng (~48px). Đây là lỗi CSS, không phải dữ liệu.
- **Cách sửa**: chuyển `white-space: pre-wrap` sang `.chat-text`; chỉnh luôn hình dáng bong bóng theo
  ngôn ngữ thiết kế: bo góc 16px với một góc 4px (đuôi bong bóng), nền `var(--bg-card)` trên nền
  `var(--bg-page)`, `max-width: 72%`, khoảng cách 6px; thêm media query ≤480px cho điện thoại.
  `chat.js` giữ nguyên vì nó dựng đúng cấu trúc `.chat-row > .chat-bubble > .chat-meta + .chat-text`.
- **Phạm vi ảnh hưởng**: chỉ file CSS dùng chung của chat; không đổi HTML, JS, dữ liệu hay resource key.
  Đã xem lại `/inbox/{id}` (nhân viên) và `/portal/chat` (khách), cả giao diện sáng và tối.
