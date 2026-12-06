# M15 - Kết quả kiểm thử

Ngày chạy: 06/12/2026. Môi trường: SQL Server `localhost\SQLEXPRESS`; `CustomerCareDB_Test` dựng lại
sạch 01→03, 05→08 (bỏ 04) và `CustomerCareDB` đã áp file 08; ứng dụng chạy tại
`http://localhost:5199` với `john` (Manager, EmployeeID 1), `david` (Support, EmployeeID 3),
`abc` (khách, CustomerID 1).

Quy ước: **PASS** = đã chạy và thấy đúng; **PARTIAL** = chạy được nhưng chưa đủ mọi ý của ca;
**FAIL** = chạy và sai; **NOT RUN** = chưa chạy. Không đánh dấu PASS cho ca chưa chạy.

## Kết quả

| Ca | Nội dung | Kết quả | Bằng chứng |
|---|---|---|---|
| T01 | Chạy `08_CareOperations.sql` hai lần | PASS | Hai lần liên tiếp `exit=0` trên `CustomerCareDB_Test`; `CONTRACT_FILE`, `CUSTOMER_HEALTH_SNAPSHOT`, `vw_CustomerHealthTrend`, `sp_SnapshotCustomerHealth` đều tồn tại; 52 dòng snapshot có trước vẫn còn (26 hôm nay + 26 hôm qua chèn tay) |
| T02 | `sp_SnapshotCustomerHealth` hai lần cùng ngày | PASS | `RowsSaved` = 26 và 26; bảng chỉ có 1 dòng/khách/ngày (26 dòng, 26 khách), bằng số khách `IsActive=1` |
| T03 | Job hằng ngày chụp lịch sử | PASS | Sau `EXEC sp_RunCareJobs`, `CUSTOMER_HEALTH_SNAPSHOT` có 26 dòng ngày hôm nay (06/12/2026); job sinh thêm 13 việc và nâng 2 phản hồi quá hạn |
| T04 | `vw_CareAlerts` có `CareUpcoming` | PASS | 8 dòng `CareUpcoming` ngày 08–09/12/2026; truy vấn kiểm `AlertDate <= hôm nay` hoặc `> hôm nay + 3` trả 0 dòng |
| T05 | `vw_CustomerHealthTrend` tính `ScoreChange` | PASS | Chèn snapshot 05/12 lùi 2 điểm: 26/26 khách có `ScoreChange = 2`, `PreviousSnapshotDate = 2026-12-05`; xoá snapshot cũ đi thì 26/26 khách `ScoreChange` NULL |
| T06 | Manager mở `/admin/care-rules` | PASS | Trang hiện 8 quy tắc (Renewal/Welcome/Survey/Follow-up/Care…), 4 hạng (Kim cương/Vàng/Bạc/Tiêu chuẩn), 3 mức SLA (Cao/Trung bình/Thấp); tab "Quy tắc chăm sóc" có trong `_AdminTabs` |
| T07 | Tạo/sửa/khoá quy tắc hợp lệ | PASS | POST tạo quy tắc trả toast OK và CSDL có dòng mới; đổi hạn mức 4 hạng + SLA 3 mức trả "Đã lưu…" và `CARE_POLICY`/`SLA_POLICY` mang giá trị mới; nút khoá/mở có dialog xác nhận của `_ConfirmDialog` |
| T08 | Quy tắc sai (Birthday lệch −40, loại chăm sóc khoá) | PASS | Sau khi sửa B-M15-02: POST lệch −40 bị chặn, không ghi CSDL; trang trả về có `var reopening = true`, dialog tự mở lại, giữ `RuleName = "ZZ invalid offset"` và `OffsetDays = -40`; câu "Số ngày lệch không đúng với sự kiện đã chọn" nằm trong `<p role="alert">` ngay dưới ô "Lệch ngày"; không còn alert đầu trang |
| T09 | Hạn mức/SLA sai bị giữ đúng miền | PASS | Gửi hạn mức 999 bị từ chối, `CARE_POLICY` vẫn 30/60/90/180; gửi lại 30/60/90/180 nhận "Đã lưu"; SLA `Resolve < First` bị từ chối, gửi lại 4/24, 8/48, 24/72 nhận "Đã lưu" |
| T10 | "Áp dụng ngay" | PASS | POST `/admin/care-rules/run` trả toast "Đã áp dụng quy tắc và chụp lịch sử điểm chăm sóc"; snapshot ngày hôm nay và việc mới xuất hiện |
| T11 | Sales/Support mở `/admin/care-rules` | PASS | `david` (Support) nhận trang "Không có quyền truy cập"; POST lên `/admin/care-rules/*` cũng bị chặn |
| T12 | Chuông nhân viên có việc 1–3 ngày tới | PASS | Chuông `john` có nhóm "Việc chăm sóc sắp tới" đếm 1, mục "Việc ngày 08/12/2026"; dữ liệu khớp `vw_CareAlerts` (EmployeeID 1) |
| T13 | Không có việc sắp tới thì nhóm phải ẩn | PASS | Sau khi sửa B-M15-01: chuông `david` (EmployeeID 3, `vw_CareAlerts` không có `CareUpcoming`) không còn icon/nhóm "Việc chăm sóc sắp tới"; chuông `john` vẫn có nhóm với badge 1. Các nhóm cũ giữ nguyên (vẫn hiện đủ nhóm kèm badge) |
| T14 | `/care/insights` có cột xu hướng | PASS | Chèn snapshot 05/12: cột hiện "+2 so với 05/12/2026"; sau khi xoá snapshot cũ, cột hiện "Chưa có dữ liệu"; truy vấn `vw_CustomerHealthTrend` khớp giá trị trên trang |
| T15 | Tải tệp hợp đồng (Manager/Sales) | PASS | POST tệp PDF vào `/contracts/1/files` trả 200; `CONTRACT_FILE` có dòng `hopdong-mau.pdf`, `application/pdf`, 15 B, `UploadedByEmployeeID=1`; trang chi tiết hiện tên, "15 B", "Nguyễn Văn An", 06/12/2026 |
| T16 | Tệp sai đuôi bị chặn | PASS | Tệp `virus.exe` bị từ chối với "Chỉ nhận tệp PDF, JPG, JPEG, PNG, DOC hoặc DOCX."; `CONTRACT_FILE` không thêm dòng, bảng trên trang không đổi. Chưa thử tệp >10 MB thật (chỉ đọc CHECK/ràng buộc service) |
| T17 | Tải xuống tệp | PASS | GET `/contracts/1/files/1` trả 200, `Content-Type: application/pdf`, 15 B đúng nội dung, `Content-Disposition: attachment; filename=hopdong-mau.pdf`, `X-Content-Type-Options: nosniff` |
| T18 | Xoá tệp | PASS | POST xoá trả "Đã xoá tệp đính kèm."; tải lại `/contracts/1/files/1` trả 404; `CONTRACT_FILE` còn 0 dòng sau khi dọn |
| T19 | Support tải lên/xoá nhưng vẫn tải xuống | PASS | `david` POST upload nhận trang "Không có quyền truy cập", không thêm tệp; GET tệp 2 trả 200; nút tải lên/xoá không hiện với Support (chỉ nút tải xuống) |
| T20 | Khách xem/tải tệp hợp đồng của mình | PASS | `abc` mở `/portal/contracts/1` thấy khối "Tệp đính kèm hợp đồng", tải `/portal/contracts/1/files/2` trả 200 đúng nội dung |
| T21 | Khách mở tệp hợp đồng khách khác | PASS | `abc` gọi `/portal/contracts/4` và `/portal/contracts/4/files/1` đều 404 (hợp đồng 4 thuộc khách 2); `/portal/contracts/1/files/999` cũng 404 |
| T22 | `dotnet build` / `dotnet test` | PASS | Build 0 lỗi (1 warning cũ `CS8604` ở `CustomerService`); `dotnet test` 222/222 PASS, gồm `LocalizationTests` với 1.320 key mỗi ngôn ngữ |
| T23 | Hồi quy M14 | PASS | Toàn bộ 222 test cũ vẫn PASS (CareFilter, CareRules, FeedbackRules, ContractRules…); kiểm tay: chuông còn nhóm "Việc chăm sóc quá hạn", `/care/create` còn loại "Khảo sát", `/care/insights` vẫn tải 200 với bảng điểm và bảng bỏ quên |

## Tổng hợp

- PASS: 23 ca (T01–T23).
- PARTIAL: 0 ca.
- FAIL: 0 ca.
- NOT RUN: 0 ca.
- `dotnet test`: **222/222 PASS**; `dotnet build`: **0 lỗi**.

## Dọn dữ liệu sau kiểm thử

- `CustomerCareDB`: 0 tệp `CONTRACT_FILE`, 0 quy tắc `ZZ%`, snapshot chỉ còn ngày 06/12/2026
  (10 dòng), `CARE_POLICY` 30/60/90/180, `SLA_POLICY` 4/24, 8/48, 24/72 — đúng trạng thái trước khi test.
- Snapshot 05/12 và tệp test trên `CustomerCareDB_Test` sẽ bị xoá lần `dotnet test` kế tiếp vì file 01
  dựng lại DB.

## Ghi chú

- T08 và T13 ban đầu FAIL/PARTIAL, đã sửa theo duyệt của người dùng và chạy lại; bằng chứng trong bảng
  là kết quả sau khi sửa. Chi tiết trong `bug-report.md`.
- T16 chưa tạo tệp >10 MB thật; phần chặn kích thước dựa vào hằng số service và CHECK
  `CONTRACT_FILE.FileSize` (1..10 MB), cần một ca riêng nếu người dùng muốn bằng chứng đầy đủ.
- Hai file `.resx` trong lúc làm đã bị ghi sai bảng mã và được phục hồi từ `.resources` đã biên dịch;
  hiện đủ 1.320 key, tiếng Việt đúng, song song VI/EN, `LocalizationTests` PASS. Hệ quả: mất các dòng
  comment phân mục trong `.resx` và thứ tự key đổi sang alphabet.
