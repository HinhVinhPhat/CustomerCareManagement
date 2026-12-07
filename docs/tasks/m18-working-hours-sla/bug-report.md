# M18 - Danh sách lỗi

Không có lỗi sản phẩm nào trong vòng kiểm thử M18.

## Ghi chú trong lúc làm

| # | Hiện tượng | Nguyên nhân | Xử lý |
|---|---|---|---|
| 1 | `sqlcmd` báo lỗi 241 khi thử hàm với chuỗi `'2026-12-07T09:00'` | Kiểu literal phụ thuộc ngôn ngữ/phiên `sqlcmd`, không phải lỗi hàm | Dùng dạng `yyyyMMdd HH:mm:ss` hoặc `CAST(... AS DATETIME2)` khi kiểm tay; test C# truyền tham số `DateTime` |
| 2 | Bản nháp `vw_FeedbackSla` thiếu `WHERE FeedbackStatus IN (N'New', N'InProgress')` | Chép thiếu mệnh đề của view gốc | Đã bổ sung trước khi chạy; test trang `/feedbacks` xác nhận |

## Sai lệch / giới hạn đã biết

- Phản hồi cũ không được tính lại hạn (xem `test-results.md` mục 3).
