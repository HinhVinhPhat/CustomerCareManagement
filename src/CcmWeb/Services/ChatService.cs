using CcmWeb.Helpers;
using CcmWeb.Models.EF;
using CcmWeb.Models.Entities;
using CcmWeb.Models.ViewModels;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CcmWeb.Services;

/// <summary>
/// Reads the chat through <c>vw_ConversationInbox</c> and writes only through the procedures of
/// <c>database/06_PortalChat.sql</c>. The access rules are repeated here so a wrong URL is refused
/// before a query runs; the database checks them again for every write.
/// </summary>
public sealed class ChatService(ApplicationDbContext db, ILogger<ChatService> logger) : IChatService
{
    public async Task<InboxViewModel> GetInboxAsync(
        int employeeId, string? role, string tab, string? q, CancellationToken ct = default)
    {
        var normalisedTab = WorkConstants.InboxTabs.Normalise(tab);

        try
        {
            var counts = await GetCountsAsync(employeeId, ct);

            var query = db.VwConversationInboxes.AsNoTracking();

            query = normalisedTab == WorkConstants.InboxTabs.Mine
                ? query.Where(v => v.AssignedEmployeeId == employeeId
                                && v.Status != WorkConstants.ChatStatus.Waiting)
                : query.Where(v => v.Status == WorkConstants.ChatStatus.Waiting);

            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim();
                query = query.Where(v => v.CustomerName.Contains(term)
                                      || (v.Phone != null && v.Phone.Contains(term)));
            }

            // Chờ nhận: việc quá hạn lên trước. Của tôi: việc vừa có tin mới lên trước.
            query = normalisedTab == WorkConstants.InboxTabs.Mine
                ? query.OrderByDescending(v => v.LastMessageTime).ThenBy(v => v.ConversationId)
                : query.OrderByDescending(v => v.IsSlaBreached)
                       .ThenByDescending(v => v.WaitingMinutes)
                       .ThenBy(v => v.ConversationId);

            var rows = await query
                .Select(v => new ChatInboxRow(
                    v.ConversationId,
                    v.CustomerName,
                    v.Phone,
                    v.Tier,
                    v.AssignedName,
                    v.Status,
                    v.LastMessagePreview,
                    v.LastMessageTime,
                    v.WaitingMinutes ?? 0,
                    v.IsSlaBreached == 1,
                    v.EscalationLevel,
                    v.IsAwaitingReply == 1))
                .ToListAsync(ct);

            return new InboxViewModel
            {
                Tab = normalisedTab,
                Q = q,
                WaitingCount = counts.Waiting,
                MineCount = counts.Mine,
                Conversations = rows
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "The chat inbox could not be read for employee {EmployeeID}.", employeeId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task<ChatCounts> GetCountsAsync(int employeeId, CancellationToken ct = default)
    {
        try
        {
            var waiting = await db.VwConversationInboxes
                .AsNoTracking()
                .CountAsync(v => v.Status == WorkConstants.ChatStatus.Waiting, ct);

            var mine = await db.VwConversationInboxes
                .AsNoTracking()
                .CountAsync(v => v.AssignedEmployeeId == employeeId
                              && v.Status == WorkConstants.ChatStatus.Open, ct);

            return new ChatCounts(waiting, mine);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "The chat counters could not be read for employee {EmployeeID}.", employeeId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task<ConversationViewModel?> GetConversationAsync(
        int conversationId, int employeeId, string? role, CancellationToken ct = default)
    {
        try
        {
            var view = await LoadAsync(conversationId, ct);
            if (view is null || !CanRead(view, employeeId, role))
            {
                return null;
            }

            var messages = await LoadMessagesAsync(conversationId, 0, employeeId, view.CustomerId, ct);

            return new ConversationViewModel
            {
                ConversationId = view.ConversationId,
                CustomerId = view.CustomerId,
                CustomerName = view.CustomerName,
                Phone = view.Phone,
                Tier = view.Tier,
                OwnerName = view.OwnerName,
                AssignedEmployeeId = view.AssignedEmployeeId,
                AssignedName = view.AssignedName,
                Status = view.Status,
                EscalationLevel = view.EscalationLevel,
                WaitingMinutes = view.WaitingMinutes ?? 0,
                IsSlaBreached = view.IsSlaBreached == 1,
                OpenedTime = view.OpenedTime,
                FirstResponseTime = view.FirstResponseTime,
                Messages = messages,
                LastMessageId = messages.Count == 0 ? 0 : messages[^1].MessageId,
                StatusKey = StatusKeyOf(view),
                CanReply = CanReply(view, employeeId, role),
                CanClose = CanClose(view, employeeId, role),
                CanAssign = CanAssign(view, role)
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "The conversation {ConversationID} could not be read.", conversationId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task<ChatPollResult?> GetPollAsync(
        int conversationId, long afterId, int employeeId, string? role, CancellationToken ct = default)
    {
        try
        {
            var view = await LoadAsync(conversationId, ct);
            if (view is null || !CanRead(view, employeeId, role))
            {
                return null;
            }

            var messages = await LoadMessagesAsync(conversationId, afterId, employeeId, view.CustomerId, ct);

            return new ChatPollResult(
                messages.Count == 0 ? afterId : messages[^1].MessageId,
                messages,
                StatusKeyOf(view),
                CanReply(view, employeeId, role));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Polling conversation {ConversationID} failed.", conversationId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task SendAsync(
        int conversationId, int employeeId, string? role, string? body, CancellationToken ct = default)
    {
        var text = CleanBody(body);

        // The database refuses too, but a wrong role should not even reach it.
        var view = await LoadAsync(conversationId, ct);
        if (view is null || !CanRead(view, employeeId, role))
        {
            throw new BusinessException("Error_ChatConversationNotFound");
        }

        try
        {
            await db.Database.ExecuteSqlRawAsync(
                "EXEC dbo.sp_SendStaffMessage @ConversationID = {0}, @EmployeeID = {1}, @Body = {2}",
                [conversationId, employeeId, text],
                ct);
        }
        catch (SqlException ex)
        {
            logger.LogWarning(ex, "sp_SendStaffMessage failed for conversation {ConversationID}.", conversationId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task<int> StartConversationAsync(
        int customerId, int employeeId, string? body, CancellationToken ct = default)
    {
        var text = CleanBody(body);

        try
        {
            var rows = await db.Database
                .SqlQueryRaw<int>(
                    "EXEC dbo.sp_StartConversationByStaff @CustomerID = {0}, @EmployeeID = {1}, @Body = {2}",
                    customerId, employeeId, text)
                .ToListAsync(ct);

            // "SELECT @conversationID AS ConversationID" - the column is the only one in the result.
            return rows.FirstOrDefault();
        }
        catch (SqlException ex)
        {
            logger.LogWarning(ex, "sp_StartConversationByStaff failed for customer {CustomerID}.", customerId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task CloseAsync(int conversationId, int employeeId, CancellationToken ct = default)
    {
        try
        {
            await db.Database.ExecuteSqlRawAsync(
                "EXEC dbo.sp_CloseConversation @ConversationID = {0}, @EmployeeID = {1}",
                [conversationId, employeeId],
                ct);
        }
        catch (SqlException ex)
        {
            logger.LogWarning(ex, "sp_CloseConversation failed for conversation {ConversationID}.", conversationId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task AssignAsync(
        int conversationId, int employeeId, int actorEmployeeId, CancellationToken ct = default)
    {
        try
        {
            await db.Database.ExecuteSqlRawAsync(
                "EXEC dbo.sp_AssignConversation @ConversationID = {0}, @EmployeeID = {1}, @ActorEmployeeID = {2}",
                [conversationId, employeeId, actorEmployeeId],
                ct);
        }
        catch (SqlException ex)
        {
            logger.LogWarning(ex, "sp_AssignConversation failed for conversation {ConversationID}.", conversationId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    // ---------------------------------------------------------------- customer portal

    public async Task<PortalChatViewModel> GetPortalChatAsync(int customerId, CancellationToken ct = default)
    {
        try
        {
            var view = await LoadOpenForCustomerAsync(customerId, ct);

            if (view is null)
            {
                return new PortalChatViewModel { StatusKey = "Chat_Status_New" };
            }

            var messages = await LoadMessagesAsync(view.ConversationId, 0, null, customerId, ct);

            return new PortalChatViewModel
            {
                ConversationId = view.ConversationId,
                AssignedName = view.AssignedName ?? string.Empty,
                Messages = messages,
                LastMessageId = messages.Count == 0 ? 0 : messages[^1].MessageId,
                StatusKey = StatusKeyOf(view)
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "The portal chat could not be read for customer {CustomerID}.", customerId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task<ChatPollResult> GetPortalPollAsync(
        int customerId, long afterId, CancellationToken ct = default)
    {
        try
        {
            var view = await LoadOpenForCustomerAsync(customerId, ct);

            if (view is null)
            {
                return new ChatPollResult(afterId, [], "Chat_Status_New", true);
            }

            var messages = await LoadMessagesAsync(view.ConversationId, afterId, null, customerId, ct);

            return new ChatPollResult(
                messages.Count == 0 ? afterId : messages[^1].MessageId,
                messages,
                StatusKeyOf(view),
                true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Polling the portal chat failed for customer {CustomerID}.", customerId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task SendCustomerAsync(int customerId, string? body, CancellationToken ct = default)
    {
        var text = CleanBody(body);

        try
        {
            await db.Database.ExecuteSqlRawAsync(
                "EXEC dbo.sp_SendCustomerMessage @CustomerID = {0}, @Body = {1}",
                [customerId, text],
                ct);
        }
        catch (SqlException ex)
        {
            logger.LogWarning(ex, "sp_SendCustomerMessage failed for customer {CustomerID}.", customerId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    // ---------------------------------------------------------------- helpers

    private Task<VwConversationInbox?> LoadAsync(int conversationId, CancellationToken ct) =>
        db.VwConversationInboxes
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.ConversationId == conversationId, ct);

    private async Task<VwConversationInbox?> LoadOpenForCustomerAsync(int customerId, CancellationToken ct) =>
        await db.VwConversationInboxes
            .AsNoTracking()
            .Where(v => v.CustomerId == customerId
                     && v.Status != WorkConstants.ChatStatus.Closed)
            .OrderByDescending(v => v.ConversationId)
            .FirstOrDefaultAsync(ct);

    /// <summary>
    /// The newest messages, oldest first, so the page can print them in order. When
    /// <paramref name="afterId"/> is 0 the screen gets the last batch (it opens scrolled to the end).
    /// </summary>
    private async Task<IReadOnlyList<ChatMessageDto>> LoadMessagesAsync(
        int conversationId, long afterId, int? employeeId, int customerId, CancellationToken ct)
    {
        var query = db.Messages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId);

        query = afterId > 0
            ? query.Where(m => m.MessageId > afterId).OrderBy(m => m.MessageId)
            : query.OrderByDescending(m => m.MessageId);

        var rows = await query
            .Take(WorkConstants.Chat.PollBatch)
            .Select(m => new
            {
                m.MessageId,
                m.Body,
                m.SenderType,
                m.SenderEmployeeId,
                EmployeeName = m.SenderEmployee == null ? null : m.SenderEmployee.FullName,
                m.SentTime
            })
            .ToListAsync(ct);

        if (afterId == 0)
        {
            rows.Reverse();
        }

        return rows
            .Select(m => new ChatMessageDto(
                m.MessageId,
                m.Body,
                // "Mine" is the reader's own message: the staff member, or the customer in the portal.
                m.SenderType == WorkConstants.ChatSenderType.Employee && employeeId is not null
                    ? m.SenderEmployeeId == employeeId
                    : m.SenderType == WorkConstants.ChatSenderType.Customer && employeeId is null,
                // The name is only printed for a colleague; the customer's own bubbles need none.
                m.SenderType == WorkConstants.ChatSenderType.Employee ? m.EmployeeName ?? string.Empty : string.Empty,
                Utils.FormatDateTime(m.SentTime)))
            .ToList();
    }

    /// <summary>
    /// A Manager reads everything, including other people's closed threads. Everybody else reads every
    /// conversation that is still open (the shared inbox), and a closed one only when it was theirs.
    /// Reading a colleague's thread is read-only: <see cref="CanReply"/> refuses the reply.
    /// </summary>
    private static bool CanRead(VwConversationInbox view, int employeeId, string? role) =>
        role == WorkConstants.Roles.Manager
        || view.Status != WorkConstants.ChatStatus.Closed
        || view.AssignedEmployeeId == employeeId;

    private static bool CanReply(VwConversationInbox view, int employeeId, string? role) =>
        view.Status != WorkConstants.ChatStatus.Closed
        && (view.FirstResponseTime is null
            || role == WorkConstants.Roles.Manager
            || view.AssignedEmployeeId == employeeId);

    private static bool CanClose(VwConversationInbox view, int employeeId, string? role) =>
        view.Status != WorkConstants.ChatStatus.Closed
        && (view.FirstResponseTime is null
            || role == WorkConstants.Roles.Manager
            || view.AssignedEmployeeId == employeeId);

    private static bool CanAssign(VwConversationInbox view, string? role) =>
        role == WorkConstants.Roles.Manager && view.Status != WorkConstants.ChatStatus.Closed;

    private static string StatusKeyOf(VwConversationInbox view) =>
        view.Status == WorkConstants.ChatStatus.Closed ? "Chat_Status_Closed"
        : view.LastSenderType is null ? "Chat_Status_New"
        : view.IsAwaitingReply == 1 ? "Chat_Status_WaitingStaff"
        : "Chat_Status_WaitingCustomer";

    private static string CleanBody(string? body)
    {
        var text = (body ?? string.Empty).Trim();

        return text.Length is 0 or > WorkConstants.Chat.BodyMaxLength
            ? throw new BusinessException("Error_ChatBodyInvalid")
            : text;
    }
}
