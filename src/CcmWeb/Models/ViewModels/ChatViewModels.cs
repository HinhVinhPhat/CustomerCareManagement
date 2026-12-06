namespace CcmWeb.Models.ViewModels;

/// <summary>
/// One row of the staff inbox, built from <c>vw_ConversationInbox</c>. <paramref name="WaitingMinutes"/>
/// and <paramref name="IsSlaBreached"/> come from the view, not from a calculation in the page.
/// </summary>
public sealed record ChatInboxRow(
    int ConversationId,
    string CustomerName,
    string? Phone,
    string Tier,
    string? AssignedName,
    string Status,
    string? LastMessagePreview,
    DateTime? LastMessageTime,
    int WaitingMinutes,
    bool IsSlaBreached,
    byte EscalationLevel,
    bool IsAwaitingReply);

/// <summary>Hai con số trên tab của hộp thư, dùng cho việc tự làm mới (polling) danh sách.</summary>
public sealed record ChatCounts(int Waiting, int Mine);

/// <summary>The inbox screen: which tab is open, the filter and the rows.</summary>
public sealed class InboxViewModel
{
    public string Tab { get; init; } = Helpers.WorkConstants.InboxTabs.Waiting;

    public string? Q { get; init; }

    /// <summary>Hội thoại chưa ai trả lời - con số trên tab, luôn đếm toàn bộ chứ không theo bộ lọc.</summary>
    public int WaitingCount { get; init; }

    /// <summary>Hội thoại đang mở mà chính người dùng phụ trách.</summary>
    public int MineCount { get; init; }

    public IReadOnlyList<ChatInboxRow> Conversations { get; init; } = [];

    public string? ErrorKey { get; init; }

    /// <summary>Câu rỗng khác nhau cho hai tab, nên trang chỉ cần một tên khoá.</summary>
    public string EmptyKey => Tab == Helpers.WorkConstants.InboxTabs.Mine
        ? "Chat_EmptyMine"
        : "Chat_EmptyWaiting";
}

/// <summary>
/// One message ready for the screen. <see cref="TimeText"/> and <see cref="SenderName"/> are formatted
/// on the server, so <c>chat.js</c> never builds a sentence and never needs a resource key.
/// </summary>
public sealed record ChatMessageDto(
    long MessageId,
    string Body,
    bool IsMine,
    string SenderName,
    string TimeText);

/// <summary>What the polling endpoint answers: the new messages plus the status line above the box.</summary>
public sealed record ChatPollResult(
    long LastMessageId,
    IReadOnlyList<ChatMessageDto> Messages,
    string StatusKey,
    bool CanReply);

/// <summary>The conversation screen of a staff member.</summary>
public sealed record ConversationViewModel
{
    public int ConversationId { get; init; }

    public int CustomerId { get; init; }

    public string CustomerName { get; init; } = string.Empty;

    public string? Phone { get; init; }

    public string Tier { get; init; } = string.Empty;

    public string? OwnerName { get; init; }

    public int? AssignedEmployeeId { get; init; }

    public string? AssignedName { get; init; }

    public string Status { get; init; } = string.Empty;

    public byte EscalationLevel { get; init; }

    public int WaitingMinutes { get; init; }

    public bool IsSlaBreached { get; init; }

    public DateTime OpenedTime { get; init; }

    public DateTime? FirstResponseTime { get; init; }

    public IReadOnlyList<ChatMessageDto> Messages { get; init; } = [];

    public long LastMessageId { get; init; }

    /// <summary>Đang chờ khách trả lời hay đang chờ nhân viên; khoá resource để trang tự dịch.</summary>
    public string StatusKey { get; init; } = "Chat_Status_WaitingStaff";

    public bool CanReply { get; init; }

    public bool CanClose { get; init; }

    /// <summary>Chỉ Manager được gán/gỡ người phụ trách (sp_AssignConversation kiểm tra lại ở DB).</summary>
    public bool CanAssign { get; init; }

    /// <summary>Danh sách để Manager chọn người phụ trách; rỗng khi không được gán.</summary>
    public IReadOnlyList<EmployeeOption> Assignees { get; init; } = [];

    /// <summary>Ô soạn tin giữ lại khi lỗi nghiệp vụ, để người dùng không mất chữ đã gõ.</summary>
    public string? Draft { get; init; }

    public string? ErrorKey { get; init; }
}

/// <summary>The chat screen of the customer portal.</summary>
public sealed record PortalChatViewModel
{
    public int? ConversationId { get; init; }

    public string AssignedName { get; init; } = string.Empty;

    public IReadOnlyList<ChatMessageDto> Messages { get; init; } = [];

    public long LastMessageId { get; init; }

    public string StatusKey { get; init; } = "Chat_Status_WaitingStaff";

    public string? Draft { get; init; }

    public string? ErrorKey { get; init; }
}
