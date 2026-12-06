using CcmWeb.Helpers;
using CcmWeb.Services;
using Microsoft.AspNetCore.Mvc;

namespace CcmWeb.ViewComponents;

/// <summary>Chuông trên thanh trên cùng; số đếm và danh sách luôn đọc từ cơ sở dữ liệu.</summary>
/// <remarks>
/// <paramref name="employeeId"/> là người đang xem: nhóm "tin nhắn chờ trả lời" cần biết việc nào đã
/// giao cho chính người đó (M12), không chỉ việc còn nằm trong hộp thư chung.
/// </remarks>
public sealed class NotificationBellViewComponent(INotificationService notifications) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync() =>
        View(await notifications.GetSummaryAsync(
            ViewContext.HttpContext.User.GetRole(),
            ViewContext.HttpContext.User.GetEmployeeID()));
}
