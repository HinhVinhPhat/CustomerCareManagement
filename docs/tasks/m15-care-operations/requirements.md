# M15 - Vận hành chăm sóc: quy tắc, nhắc trước hạn, lịch sử điểm, tệp hợp đồng

## 1. Mục tiêu

Ba việc người dùng chọn làm trước (6 việc còn lại để sau):

1. **Quản trị quy tắc chăm sóc** để Manager tự cấu hình quy tắc sinh việc, hạn mức chăm sóc theo hạng
   và hạn SLA của phản hồi, không phải sửa SQL.
2. **Nhắc việc trước hạn + lịch sử điểm chăm sóc** để việc ngày mai/3 ngày tới hiện trên chuông, và
   điểm chăm sóc có xu hướng theo ngày thay vì chỉ một con số hôm nay.
3. **Tệp đính kèm hợp đồng** để lưu bản scan/hợp đồng đã ký trong CSDL, nhân viên tải lên và khách
   xem/tải từ cổng khách.

Ngoài phạm vi (không làm trong module này): SLA theo giờ làm việc/ngày lễ, email/SMS, PDF hợp
đồng-hoá đơn, tìm kiếm toàn cục, thao tác hàng loạt/import, khuyến mãi, thanh toán online thật, kho,
đa chi nhánh.

## 2. Hiện trạng liên quan

- `CARE_RULE`, `CARE_POLICY`, `SLA_POLICY` đã có trong `database/07_CareEnhancement.sql` và có dữ
  liệu mẫu; **chưa có màn hình quản trị**. Ba bảng **không có trigger**, nên đọc/ghi bằng EF được.
- `vw_CareAlerts` chỉ có `CareOverdue`, `CareToday`, `FeedbackOverdue`.
- Điểm chăm sóc tính trực tiếp trong `vw_CustomerHealth`; **chưa có bảng lịch sử** nên không thấy
  xu hướng.
- `CONTRACT` chưa có bảng tệp; minh chứng thanh toán (`PAYMENT.Proof*`) là ảnh riêng, không dùng lại.
- Chuông nhân viên ở `src/CcmWeb/Services/NotificationService.cs`, chuông khách ở
  `PortalNotificationBellViewComponent`.
- Cổng khách đã có `/portal/contracts/{id}` và kiểm quyền sở hữu hợp đồng.

## 3. Chức năng và màn hình

### 3.1. `/admin/care-rules` (chỉ Manager)

Một trang, ba khối tách partial:

| Khối | Nội dung | Ghi chú |
|---|---|---|
| Quy tắc sinh việc (`CARE_RULE`) | Bảng: tên, loại chăm sóc, sự kiện, lệch ngày, lọc hạng, trạng thái. Thêm/sửa bằng dialog, khoá/mở bằng nút có xác nhận | Kiểm tra theo CHECK: sự kiện thuộc 5 giá trị; lệch ngày đúng dấu theo sự kiện; hạng thuộc 4 giá trị hoặc để trống; loại chăm sóc phải đang hoạt động |
| Hạn mức theo hạng (`CARE_POLICY`) | Bảng 4 hạng, sửa số ngày 7–730 tại chỗ | Một nút lưu cho cả 4 dòng |
| Hạn SLA phản hồi (`SLA_POLICY`) | Bảng 3 mức ưu tiên, sửa giờ phản hồi đầu và giờ xử lý | `ResolveHours ≥ FirstResponseHours > 0` |

Thêm nút **"Áp dụng ngay"** gọi `sp_RunCareJobs` để Manager thấy hiệu lực ngay, không phải chờ job
24 giờ; nút này cũng chụp lịch sử điểm (mục 3.2).

Mọi thay đổi chỉ ảnh hưởng lần chạy kế tiếp; không sửa việc đã sinh.

### 3.2. Nhắc trước hạn + lịch sử điểm chăm sóc

- `vw_CareAlerts` thêm loại **`CareUpcoming`**: việc `Planned` của nhân viên có `ScheduledDate` từ
  ngày mai đến hết 3 ngày tới.
- Chuông nhân viên thêm nhóm **"Việc chăm sóc sắp tới"** (đếm + tối đa 5 mục, mở `/care/{id}`),
  chỉ hiện khi có việc. Không đổi các nhóm cũ.
- Bảng **`CUSTOMER_HEALTH_SNAPSHOT`** lưu điểm và 4 thành phần theo ngày; khoá duy nhất
  `(CustomerID, SnapshotDate)`.
- Thủ tục **`sp_SnapshotCustomerHealth @SnapshotDate`** chụp lại toàn bộ `vw_CustomerHealth` cho ngày
  đó, chạy lại nhiều lần vẫn chỉ một bộ dòng (xoá rồi ghi trong cùng ngày).
- `sp_RunCareJobs` gọi thêm thủ tục chụp, nên job hằng ngày và nút "Áp dụng ngay" đều có lịch sử.
- View **`vw_CustomerHealthTrend`**: điểm hiện tại + điểm lần chụp gần nhất **trước hôm nay** +
  `ScoreChange` + ngày chụp. Khách chưa có lần chụp trước thì `ScoreChange` là NULL.
- `/care/insights` thêm cột **"So với lần chụp trước"**: mũi tên lên/xuống/ngang kèm số điểm; NULL
  hiện "chưa có dữ liệu". Không thêm biểu đồ (giữ phạm vi nhỏ).

### 3.3. Tệp đính kèm hợp đồng

- Bảng **`CONTRACT_FILE`**: tên tệp gốc, loại nội dung, kích thước, dữ liệu nhị phân, người tải lên
  (nhân viên), thời điểm. Không có trigger.
- Nhân viên: khối **"Tệp đính kèm"** trên `/contracts/{id}` liệt kê tệp, tải lên, tải xuống, xoá.
  Manager và Sales được tải lên/xoá; Support chỉ xem/tải.
- Cổng khách: khối cùng dữ liệu trên `/portal/contracts/{id}`, **chỉ xem/tải**; mọi yêu cầu kiểm
  hợp đồng thuộc đúng khách đang đăng nhập (sai → 404).
- Giới hạn: **10 MB**, đuôi `.pdf .jpg .jpeg .png .doc .docx`; tên tệp hiển thị được làm sạch, tên
  lưu giữ nguyên để tải về. Nội dung không bao giờ render thành HTML.
- Tải xuống trả `Content-Disposition: attachment`, `X-Content-Type-Options: nosniff`.

## 4. Nguồn dữ liệu

| Việc | Đối tượng CSDL |
|---|---|
| Quản trị | `CARE_RULE`, `CARE_POLICY`, `SLA_POLICY`, `CARE_TYPE` (đọc), `sp_RunCareJobs` |
| Nhắc trước hạn | `vw_CareAlerts` (mở rộng), `vw_MyCareTasks` |
| Lịch sử điểm | `CUSTOMER_HEALTH_SNAPSHOT`, `sp_SnapshotCustomerHealth`, `vw_CustomerHealthTrend`, `vw_CustomerHealth` |
| Tệp hợp đồng | `CONTRACT_FILE`, `CONTRACT` |

## 5. Phân quyền

| Màn hình / hành động | Manager | Sales | Support | Khách |
|---|---|---|---|---|
| `/admin/care-rules` và mọi POST | X | – | – | – |
| Chuông "sắp tới hạn" | X | X | X | – |
| `/care/insights` (đã có) | X | X | X | – |
| Xem/tải tệp hợp đồng (nhân viên) | X | X | X | – |
| Tải lên/xoá tệp hợp đồng | X | X | – | – |
| Xem/tải tệp ở cổng khách | – | – | – | X (chỉ hợp đồng của mình) |

## 6. Giả định

- Ba bảng cấu hình không có trigger nên ghi trực tiếp bằng EF là an toàn; vẫn không ghi cột do
  trigger sở hữu ở bảng khác.
- Tệp lưu trong CSDL (`VARBINARY(MAX)`) để Docker `down -v`/đổi máy vẫn còn dữ liệu, đúng hướng đã
  chốt.
- Một hợp đồng có nhiều tệp; không cần phiên bản. Xoá tệp là xoá thật vì đây là tệp do người dùng tải
  lên, không phải chứng từ kế toán.
- Lịch sử điểm bắt đầu từ ngày chạy file 08; không hồi tố (không có dữ liệu quá khứ để tính lại).
- "Sắp tới hạn" là 3 ngày, không cấu hình được trong module này.

## 7. Định nghĩa hoàn thành

- Chạy lại `database/08_CareOperations.sql` nhiều lần không lỗi, không mất dữ liệu.
- Manager sửa quy tắc/hạn mức/SLA qua web, dữ liệu đổi trong CSDL và job kế tiếp dùng giá trị mới.
- Chuông hiện nhóm mới khi có việc trong 3 ngày tới; không hiện khi rỗng.
- Chạy job 2 lần trong ngày chỉ tạo một bộ snapshot/ngày/khách; `/care/insights` hiện đúng tăng/giảm.
- Tải lên/tải xuống/xoá tệp hợp đồng hoạt động ở cả nhân viên và cổng khách, sai quyền trả 403/404.
- `dotnet build` 0 lỗi, `dotnet test` toàn bộ PASS (không thấp hơn 222), kiểm thử trên SQL Server thật.
- `test-results.md` ghi PASS/FAIL thật; mọi lỗi ghi vào `bug-report.md`.
