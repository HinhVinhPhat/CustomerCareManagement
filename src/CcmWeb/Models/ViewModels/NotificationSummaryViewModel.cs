namespace CcmWeb.Models.ViewModels;

/// <summary>Một việc trong nhóm thông báo: tiêu đề, dòng phụ và đường dẫn mở thẳng tới việc đó.</summary>
public sealed record NotificationItem(string Title, string Detail, string? Link);

/// <summary>
/// Một nhóm của chuông: số việc, vài việc đầu tiên và đường dẫn tới danh sách đầy đủ. Nhóm mà vai
/// trò không được mở là <c>null</c> - vừa không hiện, vừa không bị tính vào tổng trên chuông.
/// </summary>
public sealed record NotificationGroup(
    string TitleKey,
    string Icon,
    int Count,
    IReadOnlyList<NotificationItem> Items,
    string Url);

/// <summary>Nội dung chuông thông báo (design.md 3.2), luôn đọc từ cơ sở dữ liệu.</summary>
public sealed class NotificationSummaryViewModel
{
    public NotificationGroup? ExpiringContracts { get; init; }

    public NotificationGroup? OverdueFeedback { get; init; }

    public NotificationGroup? CareDue { get; init; }

    /// <summary>Việc chăm sóc quá hạn đang giao cho chính người dùng (file 07, <c>vw_CareAlerts</c>).</summary>
    public NotificationGroup? MyCareOverdue { get; init; }

    /// <summary>M15: việc chăm sóc của chính người dùng đến hạn trong 3 ngày tới.</summary>
    public NotificationGroup? MyCareUpcoming { get; init; }

    /// <summary>Yêu cầu dịch vụ khách vừa gửi mà chưa ai nhận (M10).</summary>
    public NotificationGroup? ServiceRequests { get; init; }

    /// <summary>Hội thoại chat chưa có nhân viên trả lời (M12).</summary>
    public NotificationGroup? Chats { get; init; }

    /// <summary>Các nhóm theo thứ tự hiển thị; nhóm bị ẩn không có mặt.</summary>
    public IReadOnlyList<NotificationGroup> Groups =>
        new[] { ExpiringContracts, OverdueFeedback, CareDue, MyCareOverdue, MyCareUpcoming, Chats, ServiceRequests }
            .OfType<NotificationGroup>()
            .ToList();

    public int Total => Groups.Sum(group => group.Count);
}

/// <summary>
/// Chuông của cổng khách hàng (M10). Khác chuông nhân viên ở chỗ các nhóm là việc của chính khách
/// (chờ xác nhận, chờ thanh toán, phản hồi mới, hóa đơn đến hạn) nên giữ danh sách nhóm chung.
/// </summary>
public sealed class PortalNotificationSummaryViewModel
{
    public IReadOnlyList<NotificationGroup> Groups { get; init; } = [];

    public int Total => Groups.Sum(group => group.Count);
}
