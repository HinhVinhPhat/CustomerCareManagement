# M16 - Báo cáo lỗi

Không có lỗi nào được phát hiện trong vòng kiểm thử M16.

Hai lỗi phát sinh trong lúc code đã được sửa ngay trước khi chạy test, nên không tính là lỗi kiểm thử:

1. `LocalizationTests` báo key `Search_Group_` chưa định nghĩa vì service ghép tiền tố chuỗi. Đã đổi
   sang ánh xạ tường minh `Search_Group_Customer/Contract/Feedback/Care`.
2. Test CSDL đọc nhầm cột `CodeGroup` thay vì `Code`. Đã sửa chỉ số cột trong test.
