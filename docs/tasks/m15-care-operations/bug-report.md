# M15 - Báo cáo lỗi

Ngày ghi: 06/12/2026. Nguồn: kiểm thử M15 (`test-results.md`). Trạng thái: **cả hai lỗi đã được
người dùng duyệt, sửa và chạy lại — PASS** (xem mục "Kết quả sau khi sửa" ở mỗi lỗi).

## B-M15-01 - Nhóm "Việc chăm sóc sắp tới" vẫn hiện khi rỗng

- Trạng thái: **đã sửa**.
- Mức độ: thấp (sai yêu cầu hiển thị, không sai dữ liệu).
- Ca kiểm thử: T13.
- Yêu cầu: `requirements.md` 3.2 - "Chuông nhân viên thêm nhóm **Việc chăm sóc sắp tới** (đếm + tối đa
  5 mục...), **chỉ hiện khi có việc**."
- Thực tế: chuông luôn vẽ nhóm này, kể cả khi nhân viên không có việc nào trong 3 ngày tới; nhóm hiện
  badge `0` và dòng "Không có mục nào." Các nhóm cũ trong chuông cũng luôn hiện như vậy, nên đây có
  thể là quy ước giao diện sẵn có chứ không riêng nhóm mới.
- Tái hiện: đăng nhập `david` (Support, EmployeeID 3) - `vw_CareAlerts` không có dòng `CareUpcoming`
  nào cho EmployeeID 3 - mở chuông trên trang chủ.
- Kỳ vọng: nhóm "Việc chăm sóc sắp tới" không được render khi `Count = 0`.
- Đề xuất sửa (nhỏ): trong partial chuông, bỏ qua nhóm `MyCareUpcoming` (và có thể cả các nhóm khác)
  khi `Count = 0`; hoặc chốt lại quy ước "luôn hiện đủ nhóm kèm số 0" và sửa lại câu chữ requirements.
- Phạm vi ảnh hưởng nếu sửa: `Views/Shared/_NotificationPanel.cshtml` (hoặc partial chuông tương ứng);
  không đổi SQL, không đổi service.
- Đã sửa: `Views/Shared/Components/NotificationBell/Default.cshtml` bỏ qua nhóm khi
  `Count = 0 && TitleKey == "Bell_MyCareUpcoming"`; các nhóm cũ giữ nguyên (requirements 3.2: "không
  đổi các nhóm cũ").
- Kết quả sau khi sửa (06/12/2026): `david` (EmployeeID 3) không còn nhóm này trong chuông; `john`
  (EmployeeID 1, có 1 việc ngày 08/12) vẫn thấy nhóm với badge 1. T13 → PASS.

## B-M15-02 - Lỗi nhập quy tắc hiện ở alert đầu trang, không cạnh field

- Trạng thái: **đã sửa**.
- Mức độ: thấp (trải nghiệm nhập liệu).
- Ca kiểm thử: T08.
- Yêu cầu: `docs/tasks/m15-care-operations/plan.md` T08 kỳ vọng "Bị chặn, thông báo đúng field";
  `AGENTS.md` mục 5 yêu cầu lỗi nghiệp vụ giữ dữ liệu đã nhập và hiện cạnh field.
- Thực tế: gửi quy tắc Birthday lệch −40 bị chặn đúng, nhưng trang quay về dạng tải lại: dialog thêm
  quy tắc đã đóng, dữ liệu vừa nhập mất, câu lỗi "Số ngày lệch không đúng với sự kiện đã chọn" nằm
  trong alert ở đầu nội dung thay vì cạnh ô "Lệch ngày" trong dialog.
- Tái hiện: `/admin/care-rules` → "Thêm quy tắc" → sự kiện "Sinh nhật khách hàng", lệch ngày `-40` →
  Lưu.
- Kỳ vọng: dialog mở lại, giữ dữ liệu, câu lỗi nằm ngay dưới ô "Lệch ngày".
- Đề xuất sửa: trả `CareRuleForm` đã nhập kèm `ModelState` và một cờ "mở dialog"; partial dialog đọc
  cờ đó để tự mở và in `asp-validation-for` cạnh field. Không đổi nghiệp vụ/CSDL.
- Đã sửa: `CareConfigViewModel` mang thêm `RuleForm`, `OpenRuleDialog`, `RuleErrors`;
  `AdminCareRulesController` gom lỗi ModelState theo tên field; `_CareRuleDialog.cshtml` render lại
  giá trị, in thông báo dưới đúng field và tự `showModal()`; nút "Thêm quy tắc" xoá trắng form thay vì
  `reset()` về dữ liệu vừa bị từ chối.
- Kết quả sau khi sửa (06/12/2026): POST Birthday lệch −40 trả trang có `var reopening = true`, giữ
  `RuleName`/`OffsetDays`, câu lỗi nằm trong `<p role="alert">` ngay dưới ô "Lệch ngày", không còn khối
  lỗi đầu trang. T08 → PASS.

## Lỗi đã phát hiện và sửa trong lúc làm (không cần duyệt)

- `ContractFile`/`CustomerHealthSnapshot` thiếu mapping Fluent → EF báo "requires a primary key" và
  "Invalid object name 'ContractFiles'". Đã thêm `ToTable` + `HasKey` + quan hệ trong
  `ApplicationDbContext.Custom.cs`; 222 test PASS trở lại.
- `TestDatabase` chỉ chạy 01→05 nên thiếu bảng M15; đã bổ sung 06, 07, 08 và tách kết nối cho file 01
  (chạy trên `master`).
- File 08 chạy lại bị trùng khoá `Validation_CareTypeInvalid` trong `.resx`; đã xoá dòng trùng, build
  hết cảnh báo MSB3568.
