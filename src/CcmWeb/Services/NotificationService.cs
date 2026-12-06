using CcmWeb.Helpers;
using CcmWeb.Models.EF;
using CcmWeb.Models.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace CcmWeb.Services;

/// <summary>
/// Chuông thông báo: đọc đúng ba view mà design.md 3.2 chỉ định. Câu chữ của từng việc được dịch
/// ngay tại đây bằng resource key, nên phần view chỉ việc in ra.
///
/// Mỗi nhóm nằm trong một try/catch riêng: chuông nằm trong layout nên một view hỏng không được phép
/// làm hỏng cả trang (bug-report B03). Nhóm hỏng thì ẩn đi và không bị tính vào tổng, lỗi ghi vào log
/// máy chủ.
/// </summary>
public sealed class NotificationService(
    ApplicationDbContext db,
    IStringLocalizer<SharedResource> localizer,
    ILogger<NotificationService> logger) : INotificationService
{
    public async Task<NotificationSummaryViewModel> GetSummaryAsync(
        string? role, int? employeeId = null, CancellationToken ct = default)
    {
        return new NotificationSummaryViewModel
        {
            ExpiringContracts = await LoadGroupAsync(
                "expiring contracts", GetExpiringAsync, ct),
            OverdueFeedback = DashboardRules.SeesFeedback(role)
                ? await LoadGroupAsync("overdue feedback", GetOverdueFeedbackAsync, ct)
                : null,
            CareDue = await LoadGroupAsync("care schedule", GetCareDueAsync, ct),
            MyCareOverdue = employeeId is null
                ? null
                : await LoadGroupAsync(
                    "my overdue care tasks", token => GetMyCareOverdueAsync(employeeId.Value, token), ct),
            MyCareUpcoming = employeeId is null
                ? null
                : await LoadGroupAsync(
                    "my upcoming care tasks", token => GetMyCareUpcomingAsync(employeeId.Value, token), ct),
            Chats = await LoadGroupAsync(
                "chat waiting", token => GetChatWaitingAsync(role, employeeId, token), ct),
            ServiceRequests = await LoadGroupAsync(
                "new service requests", GetServiceRequestsAsync, ct)
        };
    }

    /// <summary>Chuông của cổng khách hàng: bốn nhóm, tất cả đọc theo <paramref name="customerId"/>.</summary>
    public async Task<PortalNotificationSummaryViewModel> GetPortalSummaryAsync(
        int customerId, CancellationToken ct = default)
    {
        var groups = new List<NotificationGroup?>();

        groups.Add(await LoadGroupAsync(
            "portal pending contracts", token => GetPortalPendingAsync(customerId, token), ct));
        groups.Add(await LoadGroupAsync(
            "portal awaiting payment", token => GetPortalAwaitingPaymentAsync(customerId, token), ct));
        groups.Add(await LoadGroupAsync(
            "portal request replies", token => GetPortalRequestRepliesAsync(customerId, token), ct));
        groups.Add(await LoadGroupAsync(
            "portal invoice due", token => GetPortalInvoiceDueAsync(customerId, token), ct));
        groups.Add(await LoadGroupAsync(
            "portal pending surveys", token => GetPortalSurveysAsync(customerId, token), ct));

        return new PortalNotificationSummaryViewModel
        {
            Groups = groups.OfType<NotificationGroup>().ToList()
        };
    }

    private async Task<NotificationGroup> GetPortalPendingAsync(int customerId, CancellationToken ct)
    {
        var query = db.VwContractInfos
            .AsNoTracking()
            .Where(view => view.CustomerId == customerId
                        && view.Status == WorkConstants.ContractStatus.Sent);

        var count = await query.CountAsync(ct);

        var rows = await query
            .OrderBy(view => view.SentDate)
            .ThenBy(view => view.ContractId)
            .Take(WorkConstants.Bell.ItemsPerGroup)
            .Select(view => new { view.ContractId })
            .ToListAsync(ct);

        var items = rows
            .Select(row => new NotificationItem(
                localizer["Portal_Bell_Item_Contract", row.ContractId],
                localizer["Portal_Bell_Detail_Pending"],
                $"/portal/contracts/{row.ContractId}"))
            .ToList();

        return new NotificationGroup(
            "Portal_Bell_PendingConfirmation", "fa-file-signature", count, items, "/portal/contracts");
    }

    private async Task<NotificationGroup> GetPortalAwaitingPaymentAsync(int customerId, CancellationToken ct)
    {
        // "Chờ thanh toán" chỉ khi hợp đồng đã có hóa đơn mở - đúng luồng sp_IssueInvoice.
        var openInvoiceContracts = db.VwInvoiceInfos
            .AsNoTracking()
            .Where(view => view.CustomerId == customerId
                        && view.Status == WorkConstants.InvoiceStatus.Issued)
            .Select(view => view.ContractId);

        var query = db.VwContractInfos
            .AsNoTracking()
            .Where(view => view.CustomerId == customerId
                        && view.Status == WorkConstants.ContractStatus.AwaitingPayment
                        && openInvoiceContracts.Contains(view.ContractId));

        var count = await query.CountAsync(ct);

        var rows = await query
            .OrderBy(view => view.EndDate)
            .ThenBy(view => view.ContractId)
            .Take(WorkConstants.Bell.ItemsPerGroup)
            .Select(view => new { view.ContractId, view.TotalValue })
            .ToListAsync(ct);

        var items = rows
            .Select(row => new NotificationItem(
                localizer["Portal_Bell_Item_Contract", row.ContractId],
                localizer["Portal_Bell_Detail_AwaitingPayment", Utils.FormatMoney(row.TotalValue)],
                $"/portal/contracts/{row.ContractId}"))
            .ToList();

        return new NotificationGroup(
            "Portal_Bell_AwaitingPayment", "fa-money-check-dollar", count, items, "/portal/contracts");
    }

    private async Task<NotificationGroup> GetPortalRequestRepliesAsync(int customerId, CancellationToken ct)
    {
        var query = db.VwServiceRequestInfos
            .AsNoTracking()
            .Where(view => view.CustomerId == customerId
                        && (view.Status == WorkConstants.ServiceRequestStatus.InProgress
                            || view.Status == WorkConstants.ServiceRequestStatus.Completed)
                        && view.Response != null);

        var count = await query.CountAsync(ct);

        var rows = await query
            .OrderByDescending(view => view.CreatedTime)
            .Take(WorkConstants.Bell.ItemsPerGroup)
            .Select(view => new { view.RequestId, view.Title, view.Status })
            .ToListAsync(ct);

        var items = rows
            .Select(row => new NotificationItem(
                row.Title,
                localizer["Portal_Bell_Detail_Reply", localizer.Label("ServiceRequest_Status", row.Status)],
                $"/portal/requests/{row.RequestId}"))
            .ToList();

        return new NotificationGroup(
            "Portal_Bell_RequestReplies", "fa-headset", count, items, "/portal/requests");
    }

    private async Task<NotificationGroup> GetPortalInvoiceDueAsync(int customerId, CancellationToken ct)
    {
        var dueLimit = DateOnly.FromDateTime(DateTime.Today).AddDays(WorkConstants.Bell.PortalInvoiceDueDays);

        var query = db.VwInvoiceInfos
            .AsNoTracking()
            .Where(view => view.CustomerId == customerId
                        && view.Status == WorkConstants.InvoiceStatus.Issued
                        && view.DueDate <= dueLimit);

        var count = await query.CountAsync(ct);

        var rows = await query
            .OrderBy(view => view.DueDate)
            .Take(WorkConstants.Bell.ItemsPerGroup)
            .Select(view => new { view.InvoiceId, view.InvoiceNo, view.ContractId, view.DueDate })
            .ToListAsync(ct);

        var items = rows
            .Select(row => new NotificationItem(
                row.InvoiceNo,
                localizer["Portal_Bell_Detail_Due", Utils.FormatDate(row.DueDate)],
                $"/portal/contracts/{row.ContractId}"))
            .ToList();

        return new NotificationGroup(
            "Portal_Bell_InvoiceDue", "fa-file-invoice-dollar", count, items, "/portal/contracts");
    }

    /// <summary>Chạy một nhóm; lỗi thì ghi log và trả <c>null</c> để nhóm đó chỉ đơn giản là không hiện.</summary>
    private async Task<NotificationGroup?> LoadGroupAsync(
        string blockName, Func<CancellationToken, Task<NotificationGroup>> load, CancellationToken ct)
    {
        try
        {
            return await load(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "The {Block} notification group could not be read.", blockName);
            return null;
        }
    }

    private async Task<NotificationGroup> GetExpiringAsync(CancellationToken ct)
    {
        var count = await db.VwExpiringContracts.AsNoTracking().CountAsync(ct);

        var rows = await db.VwExpiringContracts
            .AsNoTracking()
            .OrderBy(view => view.EndDate)
            .ThenBy(view => view.ContractId)
            .Take(WorkConstants.Bell.ItemsPerGroup)
            .Select(view => new
            {
                view.ContractId,
                view.CustomerName,
                view.EndDate,
                view.DaysRemaining
            })
            .ToListAsync(ct);

        var items = rows
            .Select(row => new NotificationItem(
                row.CustomerName,
                localizer["Bell_Item_Expiring", Utils.FormatDate(row.EndDate), row.DaysRemaining ?? 0],
                $"/contracts/{row.ContractId}"))
            .ToList();

        return new NotificationGroup(
            "Bell_ExpiringContracts", "fa-file-contract", count, items,
            "/contracts?expiring=true");
    }

    private async Task<NotificationGroup> GetOverdueFeedbackAsync(CancellationToken ct)
    {
        var query = db.VwOpenFeedbacks
            .AsNoTracking()
            .Where(view => view.IsOverdue == 1);

        var count = await query.CountAsync(ct);

        var rows = await query
            .OrderBy(view => view.Priority)
            .ThenBy(view => view.DueDate)
            .Take(WorkConstants.Bell.ItemsPerGroup)
            .Select(view => new { view.FeedbackId, view.CustomerName, view.DueDate })
            .ToListAsync(ct);

        var items = rows
            .Select(row => new NotificationItem(
                row.CustomerName,
                localizer["Bell_Item_FeedbackOverdue", Utils.FormatDate(row.DueDate)],
                $"/feedbacks/{row.FeedbackId}"))
            .ToList();

        return new NotificationGroup(
            "Bell_OverdueFeedback", "fa-comment-dots", count, items,
            "/feedbacks?overdue=true");
    }

    /// <summary>
    /// Hội thoại chat đang chờ nhân viên trả lời (M12). Nhóm này là lý do không hội thoại nào bị bỏ
    /// quên: nó gồm hội thoại chưa ai nhận (hộp thư chung), hội thoại đã giao cho chính người dùng và - với
    /// quản lý - mọi hội thoại. Nhờ vậy người vừa được giao việc cũng thấy việc của mình trên chuông.
    /// </summary>
    private async Task<NotificationGroup> GetChatWaitingAsync(
        string? role, int? employeeId, CancellationToken ct)
    {
        var query = db.VwConversationInboxes
            .AsNoTracking()
            .Where(view => view.Status != WorkConstants.ChatStatus.Closed
                        && view.IsAwaitingReply == 1
                        && (view.Status == WorkConstants.ChatStatus.Waiting
                            || view.AssignedEmployeeId == employeeId
                            || role == WorkConstants.Roles.Manager));

        var count = await query.CountAsync(ct);

        var rows = await query
            .OrderByDescending(view => view.IsSlaBreached)
            .ThenByDescending(view => view.WaitingMinutes)
            .Take(WorkConstants.Bell.ItemsPerGroup)
            .Select(view => new { view.ConversationId, view.CustomerName, view.WaitingMinutes, view.IsSlaBreached })
            .ToListAsync(ct);

        var items = rows
            .Select(row => new NotificationItem(
                row.CustomerName,
                localizer[
                    row.IsSlaBreached == 1 ? "Bell_Item_ChatLate" : "Bell_Item_ChatWaiting",
                    row.WaitingMinutes ?? 0],
                $"/inbox/{row.ConversationId}"))
            .ToList();

        return new NotificationGroup(
            "Bell_ChatWaiting", "fa-comment-dots", count, items, "/inbox");
    }

    private async Task<NotificationGroup> GetCareDueAsync(CancellationToken ct)    {
        var query = db.VwCareSchedules
            .AsNoTracking()
            .Where(view => view.ScheduleStatus == WorkConstants.ScheduleStatus.Overdue
                        || view.ScheduleStatus == WorkConstants.ScheduleStatus.Today);

        var count = await query.CountAsync(ct);

        var rows = await query
            .OrderBy(view => view.NextAppointmentDate)
            .ThenBy(view => view.CustomerName)
            .Take(WorkConstants.Bell.ItemsPerGroup)
            .Select(view => new
            {
                view.CustomerId,
                view.CustomerName,
                view.CareType,
                view.NextAppointmentDate
            })
            .ToListAsync(ct);

        var items = rows
            .Select(row => new NotificationItem(
                row.CustomerName,
                localizer[
                    "Bell_Item_Care",
                    localizer.Label("CareType", row.CareType),
                    Utils.FormatDate(row.NextAppointmentDate)],
                $"/customers/{row.CustomerId}"))
            .ToList();

        return new NotificationGroup(
            "Bell_CareDue", "fa-heart", count, items, "/care");
    }

    /// <summary>Yêu cầu khách vừa gửi mà chưa ai nhận: đúng việc nhân viên phải phân công trước.</summary>
    private async Task<NotificationGroup> GetServiceRequestsAsync(CancellationToken ct)
    {
        var query = db.VwServiceRequestInfos
            .AsNoTracking()
            .Where(view => view.Status == WorkConstants.ServiceRequestStatus.New
                        && view.AssignedEmployeeId == null);

        var count = await query.CountAsync(ct);

        var rows = await query
            .OrderBy(view => view.Priority)
            .ThenBy(view => view.CreatedTime)
            .Take(WorkConstants.Bell.ItemsPerGroup)
            .Select(view => new
            {
                view.RequestId,
                view.CustomerName,
                view.Title,
                view.CreatedTime
            })
            .ToListAsync(ct);

        var items = rows
            .Select(row => new NotificationItem(
                row.Title,
                localizer["Bell_Item_ServiceRequest", row.CustomerName, Utils.FormatDateTime(row.CreatedTime)],
                $"/service-requests/{row.RequestId}"))
            .ToList();

        return new NotificationGroup(
            "Bell_ServiceRequests", "fa-headset", count, items, "/service-requests?status=New");
    }

    /// <summary>
    /// Việc chăm sóc đã quá ngày mà vẫn còn Planned và đang giao cho chính người dùng (file 07,
    /// <c>vw_CareAlerts</c>). Khác nhóm "lịch chăm sóc" ở chỗ nó chỉ đếm việc của tôi và mở thẳng việc đó.
    /// </summary>
    private async Task<NotificationGroup> GetMyCareOverdueAsync(int employeeId, CancellationToken ct)
    {
        var query = db.VwCareAlerts
            .AsNoTracking()
            .Where(view => view.EmployeeId == employeeId
                        && view.AlertType == WorkConstants.CareAlertType.CareOverdue);

        var count = await query.CountAsync(ct);

        var rows = await query
            .OrderBy(view => view.AlertDate)
            .Take(WorkConstants.Bell.ItemsPerGroup)
            .Select(view => new { view.RefId, view.AlertDate })
            .ToListAsync(ct);

        var items = rows
            .Select(row => new NotificationItem(
                localizer["Bell_Item_MyCareOverdue", Utils.FormatDate(row.AlertDate)],
                localizer["Bell_Detail_MyCareOverdue"],
                $"/care/{row.RefId}"))
            .ToList();

        return new NotificationGroup(
            "Bell_MyCareOverdue", "fa-heart-crack", count, items, "/care?tab=mine");
    }

    /// <summary>
    /// M15: việc chăm sóc đang giao cho chính người dùng và đến hạn trong 3 ngày tới
    /// (<c>vw_CareAlerts</c>, loại <c>CareUpcoming</c>). Không có việc thì nhóm trả về 0 mục và
    /// chuông tự ẩn nhóm.
    /// </summary>
    private async Task<NotificationGroup> GetMyCareUpcomingAsync(int employeeId, CancellationToken ct)
    {
        var query = db.VwCareAlerts
            .AsNoTracking()
            .Where(view => view.EmployeeId == employeeId
                        && view.AlertType == WorkConstants.CareAlertType.CareUpcoming);

        var count = await query.CountAsync(ct);

        var rows = await query
            .OrderBy(view => view.AlertDate)
            .Take(WorkConstants.Bell.ItemsPerGroup)
            .Select(view => new { view.RefId, view.AlertDate })
            .ToListAsync(ct);

        var items = rows
            .Select(row => new NotificationItem(
                localizer["Bell_Item_MyCareUpcoming", Utils.FormatDate(row.AlertDate)],
                localizer["Bell_Detail_MyCareUpcoming"],
                $"/care/{row.RefId}"))
            .ToList();

        return new NotificationGroup(
            "Bell_MyCareUpcoming", "fa-calendar-day", count, items, "/care?tab=mine");
    }

    /// <summary>Khảo sát còn chờ khách trả lời (<c>vw_PendingSurvey</c>, trong 90 ngày gần nhất).</summary>
    private async Task<NotificationGroup> GetPortalSurveysAsync(int customerId, CancellationToken ct)
    {
        var query = db.VwPendingSurveys
            .AsNoTracking()
            .Where(view => view.CustomerId == customerId);

        var count = await query.CountAsync(ct);

        var rows = await query
            .OrderByDescending(view => view.EventDate)
            .Take(WorkConstants.Bell.ItemsPerGroup)
            .Select(view => new { view.CareId, view.CareType, view.EventDate })
            .ToListAsync(ct);

        var items = rows
            .Select(row => new NotificationItem(
                localizer.Label("CareType", row.CareType),
                localizer["Portal_Bell_Detail_Survey", Utils.FormatDate(row.EventDate)],
                $"/portal/surveys/{row.CareId}"))
            .ToList();

        return new NotificationGroup(
            "Portal_Bell_PendingSurveys", "fa-clipboard-question", count, items, "/portal/surveys");
    }
}
