# M10 - Kế hoạch triển khai

Theo `requirements.md`. Không đổi CSDL, không chạy lại file SQL. Làm tuần tự 6 bước, build + test
sau mỗi bước gộp (1-2), bước cuối E2E một mạch trên SQL Server thật.

## Bước 1 - Màn hình nhân viên "Yêu cầu dịch vụ" (P1.1)

Tệp mới:

| Tệp | Nội dung |
|---|---|
| `src/CcmWeb/Models/ViewModels/ServiceRequestViewModels.cs` | `ServiceRequestListRow` (từ `vw_ServiceRequestInfo`), `ServiceRequestListViewModel` (bộ lọc + phân trang), `ServiceRequestDetailViewModel` (yêu cầu + danh sách nhân viên để phân công + quyền), form cập nhật trạng thái |
| `src/CcmWeb/Services/IServiceRequestService.cs` / `ServiceRequestService.cs` | `GetListAsync`, `GetDetailAsync`, `AssignAsync` (`sp_AssignServiceRequest`), `UpdateStatusAsync` (`sp_UpdateServiceRequestStatus`); dịch 50023/50024/50003 thành `BusinessException` tiếng Việt; không trả entity tracked |
| `src/CcmWeb/Controllers/ServiceRequestsController.cs` | `[Authorize(Roles = Manager, Sales, Support)]`; route `/service-requests`, `/service-requests/{id}`, POST `/service-requests/{id}/assign`, POST `/service-requests/{id}/status`; antiforgery mặc định |
| `src/CcmWeb/Views/ServiceRequests/Index.cshtml` | Header + `_FilterBar` + `_Table` + `_Pager` |
| `src/CcmWeb/Views/ServiceRequests/_FilterBar.cshtml` | Trạng thái (`WorkConstants.ServiceRequestStatus.All`), ưu tiên, loại dịch vụ, người phụ trách, từ khóa; nút Xoá lọc |
| `src/CcmWeb/Views/ServiceRequests/_Table.cshtml` + `_Row.cshtml` | Mã, khách, loại, tiêu đề, ưu tiên (badge), trạng thái (badge), người phụ trách, gửi lúc, nút xem |
| `src/CcmWeb/Views/ServiceRequests/Details.cshtml` | Khung + partial |
| `src/CcmWeb/Views/ServiceRequests/_DetailInfo.cshtml` | Thông tin yêu cầu, link khách/hợp đồng |
| `src/CcmWeb/Views/ServiceRequests/_DetailActions.cshtml` | Form phân công (select nhân viên active), form cập nhật trạng thái + phản hồi; ConfirmDialog cho Cancelled |

Tệp sửa:

- `Views/Shared/_Sidebar.cshtml`: mục "Yêu cầu dịch vụ" (`/service-requests`) cho Manager/Sales/Support,
  icon `fa-headset`, đặt cạnh Phản hồi.
- `Views/Shared/Components/NotificationBell/Default.cshtml`: không sửa; nhóm mới do service trả về.
- `Services/NotificationService.cs`: thêm nhóm `ServiceRequests` (New, chưa phân công, ưu tiên 1 trước)
  đọc `vw_ServiceRequestInfo`; `NotificationSummaryViewModel` thêm thuộc tính.
- `Services/DashboardService.cs` + `Models/ViewModels/DashboardViewModel.cs`: thêm
  `PendingConfirmationCount`, `AwaitingPaymentCount`, `OpenServiceRequests` (đếm trên
  `vw_ContractInfo` / `vw_ServiceRequestInfo`); từng số có thể lỗi độc lập như các khối hiện có.
- `Views/Home/Dashboard/_KpiCards.cshtml`: thêm 3 thẻ, giữ quy tắc ẩn theo vai trò
  (`Support` vẫn không thấy doanh thu).
- `Resources/SharedResource.resx` + `.en.resx`: nhóm key `ServiceRequest_*`, `Nav_ServiceRequests`,
  `Dashboard_Kpi_PendingConfirmation*`, `Dashboard_Kpi_AwaitingPayment*`, `Dashboard_Kpi_OpenRequests*`,
  `Bell_ServiceRequests`, `Bell_Item_ServiceRequest`, `Error_ServiceRequest_*`.

## Bước 2 - Kiểm tra bước 1

Build 0 lỗi, `dotnet test` 222/222, chạy app, E2E bằng curl + browser-use:
danh sách/lọc, phân công (New → InProgress), Completed kèm phản hồi (CompletedDate DB điền),
lỗi 50024 khi chưa phân công, khách mở `/service-requests` bị chuyển `/portal`.

## Bước 3 - Chuông portal (P1.2)

Tệp mới:

| Tệp | Nội dung |
|---|---|
| `src/CcmWeb/ViewComponents/PortalNotificationBellViewComponent.cs` | Lấy `customerID` từ claim, gọi service |
| `src/CcmWeb/Views/Shared/Components/PortalNotificationBell/Default.cshtml` | Cùng markup `#bell/#bellBtn/#bellPanel` của nhân viên, chỉ dùng key `Portal_Bell_*` |

Tệp sửa:

- `Services/INotificationService.cs` + `NotificationService.cs`: thêm
  `GetPortalSummaryAsync(int customerId)`, 4 nhóm như requirements P1.2, mỗi nhóm try/catch riêng,
  câu chữ dịch tại service; dùng `vw_ContractInfo`, `vw_InvoiceInfo`, `vw_ServiceRequestInfo` lọc theo
  `CustomerID`.
- `Views/Shared/_PortalTopbar.cshtml`: render component cạnh `_LanguageSwitch`/`_ThemeSwitch`.
- resx: `Portal_Bell_*` (VI + EN).
- `site.js`: nếu toggle chuông đang gắn theo `#bellBtn` thì dùng lại; chỉ thêm nếu selector cứng.

## Bước 4 - Tổng quan portal (P1.3)

- `Models/ViewModels/PortalViewModels.cs`: `PortalOverview` thêm `PendingConfirmation`,
  `AwaitingPayment`; thêm record `PortalTodoItem(string Title, string Detail, string Link)` và
  `IReadOnlyList<PortalTodoItem> Todo` trong `PortalHomeViewModel`.
- `Services/CustomerPortalService.cs`: `GetOverviewAsync` đếm thêm 2 số từ `vw_ContractInfo`;
  thêm `GetTodoAsync(customerId)` (HĐ Sent + hóa đơn Issued đến hạn 7 ngày, tối đa 5 dòng).
- `Controllers/PortalController.cs`: truyền Todo vào VM.
- `Views/Portal/_PortalKpiCards.cshtml`: 6 thẻ (lưới `md:grid-cols-3`), 2 thẻ mới link `/portal/contracts`.
- `Views/Portal/Index.cshtml` + partial mới `Views/Portal/_PortalTodo.cshtml`: khối "Việc cần làm",
  ẩn hoàn toàn khi danh sách rỗng.
- resx: `Portal_Kpi_*`, `Portal_Todo_*`.

## Bước 5 - Nhắc sinh nhật (P2.1)

- `Services/CareService.cs` + `Models/ViewModels/CareViewModels.cs`: `GetBirthdaysThisMonthAsync`
  (khách active, `DateOfBirth` khác NULL, tháng hiện tại; hiện tên, ngày, tuổi, link hồ sơ).
- `Views/Care/Index.cshtml` + partial `_BirthdayCard.cshtml`: khối riêng, ẩn khi không có ai.
- resx: `Care_Birthday_*`.

## Bước 6 - Tài liệu, kiểm thử cuối, bàn giao

- Cập nhật `docs/design.md`: thêm trang `/service-requests` vào sitemap (mục 4), quyền 3 vai trò
  (mục 5), mô tả chuông portal (mục 3.2) - chỉ vài dòng.
- `dotnet build` + `dotnet test`; E2E toàn mạch trên SQL Server Express (không InMemory/SQLite):
  1. `david` mở yêu cầu mới của khách 4, phân công mình, trả lời, hoàn tất.
  2. `abc` thấy phản hồi + chuông; `susan` thấy số đếm dashboard.
  3. Kiểm tra quyền khách A/B và chặn khách vào trang nhân viên.
  4. Ghi `docs/tasks/m10-service-requests-portal-ux/test-results.md` trung thực.
- Dọn dữ liệu test phát sinh (báo chủ dự án trước khi xoá).

## Thứ tự và ước lượng

| Bước | Nội dung | Ghi chú |
|---|---|---|
| 1 | Trang yêu cầu dịch vụ + KPI dashboard + chuông nhân viên | Nặng nhất |
| 2 | Test bước 1 | |
| 3 | Chuông portal | |
| 4 | Tổng quan portal | |
| 5 | Sinh nhật | |
| 6 | Docs + E2E + test-results | |

## Rủi ro kỹ thuật

- `sp_UpdateServiceRequestStatus` trả lỗi 50024 cho 2 trường hợp khác nhau (trạng thái sai, chưa phân
  công) - app dịch chung thành một thông điệp tiếng Việt đúng cả hai, hoặc tách theo `@Status`.
- Chuông portal nằm trong layout nên một truy vấn lỗi không được làm hỏng trang: giữ mô hình
  try/catch từng nhóm như `NotificationService` hiện tại.
- `vw_InvoiceInfo` trả `OUTER APPLY` payment mới nhất: hóa đơn chờ thanh toán lọc `Status = Issued`,
  không lọc theo payment.
- Không viết EF vào `SERVICE_REQUEST` để tránh lệch quy tắc DB (dù bảng không có trigger).
