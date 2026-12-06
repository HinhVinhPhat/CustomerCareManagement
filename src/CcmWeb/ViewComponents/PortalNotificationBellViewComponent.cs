using CcmWeb.Helpers;
using CcmWeb.Services;
using Microsoft.AspNetCore.Mvc;

namespace CcmWeb.ViewComponents;

/// <summary>
/// Chuông của cổng khách hàng (M10). Chỉ đọc dữ liệu của khách trong cookie; không có claim khách
/// thì component trả danh sách rỗng thay vì gọi cơ sở dữ liệu.
/// </summary>
public sealed class PortalNotificationBellViewComponent(INotificationService notifications) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        if (ViewContext.HttpContext.User.GetCustomerID() is not { } customerId)
        {
            return View(new Models.ViewModels.PortalNotificationSummaryViewModel());
        }

        return View(await notifications.GetPortalSummaryAsync(customerId));
    }
}
