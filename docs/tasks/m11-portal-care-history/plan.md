# M11 - Kế hoạch triển khai

Theo `requirements.md`. Không đổi CSDL. Một bước code, một bước kiểm.

## Bước 1 - Tab "Chăm sóc" `/portal/care`

Tệp mới:

| Tệp | Nội dung |
|---|---|
| `src/CcmWeb/Views/Portal/Cares.cshtml` | Header + khối lỗi + card chứa partial, theo mẫu `Feedbacks.cshtml` |
| `src/CcmWeb/Views/Portal/_PortalCares.cshtml` | Bảng: Ngày chăm sóc, Loại chăm sóc, Nhân viên, Lịch hẹn kế tiếp; dòng rỗng |

Tệp sửa:

| Tệp | Nội dung |
|---|---|
| `src/CcmWeb/Helpers/PortalNavigation.cs` | Thêm `("care", "Portal_Nav_Care", "fa-heart", "/portal/care")` sau mục requests |
| `src/CcmWeb/Models/ViewModels/PortalViewModels.cs` | `PortalCareRow(CareId, CareDate, CareType, EmployeeName, NextAppointmentDate)`, `PortalCaresViewModel` (Cares + ErrorKey) |
| `src/CcmWeb/Services/ICustomerPortalService.cs` | `GetCaresAsync(int customerId, ...)` |
| `src/CcmWeb/Services/CustomerPortalService.cs` | Đọc `CARE` + `EMPLOYEE.FullName` lọc theo `CustomerId`, `OrderByDescending(CareDate).ThenByDescending(CareId)`; không trả entity tracked |
| `src/CcmWeb/Controllers/PortalController.cs` | `[HttpGet("/portal/care")]` như các tab khác: claim -> service -> view; lỗi nghiệp vụ -> `ErrorKey` |
| `Resources/SharedResource.resx` + `.en.resx` | `Portal_Nav_Care`, `Portal_Care_Title`, `Portal_Care_Subtitle`, `Portal_NoCares`, `Portal_Care_Date`, `Portal_Care_Type`, `Portal_Care_Staff`, `Portal_Care_NextAppointment`, `Portal_Care_NoNext` (VI + EN) |

## Bước 2 - Kiểm thử

- `dotnet build` 0 lỗi, `dotnet test` 222/222 (LocalizationTests kiểm key mới hai file).
- Chạy app, đăng nhập `abc` và `emily`: kiểm số dòng, cột, lịch hẹn, không có Content/Result.
- Nhân viên mở `/portal/care` -> chặn (302 theo cấu hình role, không phải trang khách).
- Ghi `test-results.md` trung thực (kể cả phần chưa kiểm bằng trình duyệt).

## Rủi ro

- `CARE` không có trigger, đọc trực tiếp bằng EF là an toàn (đã dùng ở `CareService`).
- `docs/design.md` hiện không có mục portal; không thêm tài liệu màn hình portal ngoài phạm vi M11.
