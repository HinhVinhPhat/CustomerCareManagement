using CcmWeb.Models.ViewModels;

namespace CcmWeb.Services;

/// <summary>
/// The chat between a customer and the staff (M12). Every write goes through the procedures of
/// <c>database/06_PortalChat.sql</c>; the service never INSERTs into <c>CONVERSATION</c> or
/// <c>MESSAGE</c>, so "one open conversation per customer", auto-claim and the SLA stay in the database.
/// </summary>
public interface IChatService
{
    /// <summary>The staff inbox: the waiting tab and the "assigned to me" tab.</summary>
    Task<InboxViewModel> GetInboxAsync(
        int employeeId, string? role, string tab, string? q, CancellationToken ct = default);

    /// <summary>Chỉ hai con số của hai tab - đủ để làm mới hộp thư mỗi 20 giây mà không tải lại cả bảng.</summary>
    Task<ChatCounts> GetCountsAsync(int employeeId, CancellationToken ct = default);

    /// <summary>Null when the conversation does not exist or the role may not read it.</summary>
    Task<ConversationViewModel?> GetConversationAsync(
        int conversationId, int employeeId, string? role, CancellationToken ct = default);

    /// <summary>Messages newer than <paramref name="afterId"/> plus the current status line.</summary>
    Task<ChatPollResult?> GetPollAsync(
        int conversationId, long afterId, int employeeId, string? role, CancellationToken ct = default);

    Task SendAsync(
        int conversationId, int employeeId, string? role, string? body, CancellationToken ct = default);

    /// <summary>Staff starts the conversation; returns the new conversation id.</summary>
    Task<int> StartConversationAsync(
        int customerId, int employeeId, string? body, CancellationToken ct = default);

    Task CloseAsync(int conversationId, int employeeId, CancellationToken ct = default);

    Task AssignAsync(
        int conversationId, int employeeId, int actorEmployeeId, CancellationToken ct = default);

    // ---------------------------------------------------------------- customer portal

    Task<PortalChatViewModel> GetPortalChatAsync(int customerId, CancellationToken ct = default);

    Task<ChatPollResult> GetPortalPollAsync(int customerId, long afterId, CancellationToken ct = default);

    Task SendCustomerAsync(int customerId, string? body, CancellationToken ct = default);
}
