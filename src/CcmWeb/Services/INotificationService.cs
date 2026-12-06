using CcmWeb.Models.ViewModels;

namespace CcmWeb.Services;

public interface INotificationService
{
    /// <summary>
    /// Nội dung chuông thông báo (design.md 3.2): mỗi nhóm một số đếm, tối đa ba việc và đường dẫn
    /// tới danh sách đầy đủ. Nhóm mà vai trò không được mở là <c>null</c>.
    /// </summary>
    Task<NotificationSummaryViewModel> GetSummaryAsync(
        string? role, int? employeeId = null, CancellationToken ct = default);

    /// <summary>
    /// Chuông của cổng khách hàng (M10): chỉ việc của chính khách <paramref name="customerId"/> -
    /// hợp đồng chờ xác nhận / chờ thanh toán, yêu cầu dịch vụ có phản hồi mới, hóa đơn sắp đến hạn.
    /// </summary>
    Task<PortalNotificationSummaryViewModel> GetPortalSummaryAsync(
        int customerId, CancellationToken ct = default);
}
