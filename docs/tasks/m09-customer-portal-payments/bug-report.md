# M09 - Báo cáo lỗi

Ghi theo quy trình `ccm-workflow`: triệu chứng → nguyên nhân → cách sửa → phạm vi ảnh hưởng.
Lỗi dưới đây do người dùng phát hiện khi xem lại cổng khách; là sửa nhỏ, đã sửa và kiểm tra ngay.

## B01 - Danh sách hợp đồng ở cổng khách không có nút xem chi tiết

- **Trạng thái**: đã sửa trong `src/CcmWeb/Views/Portal/_PortalContracts.cshtml`.
- **Triệu chứng**: trang `/portal/contracts` chỉ có mã hợp đồng là link, không có nút rõ ràng; người
  dùng không biết bấm vào đâu để xem chi tiết.
- **Nguyên nhân**: thiếu cột thao tác; trang chi tiết `/portal/contracts/{id}` và action đã có từ trước.
- **Cách sửa**: thêm cột **Thao tác** bên phải với nút icon mắt + chữ `Common_View` (VI "Xem", EN
  "View"), cùng kiểu với danh sách yêu cầu dịch vụ. Giữ nguyên link ở mã hợp đồng.
- **Phạm vi ảnh hưởng**: chỉ partial dùng chung của danh sách hợp đồng cổng khách; không đổi dữ liệu,
  service hay phân quyền.
- **Kiểm tra**: 6/6 hợp đồng của khách `abc` mở được (200); hợp đồng của khách khác trả 404 (đúng
  phân quyền, không lộ dữ liệu).
