using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class VwConversationInbox
{
    public int ConversationId { get; set; }

    public int CustomerId { get; set; }

    public string CustomerName { get; set; } = null!;

    public string? Phone { get; set; }

    public string Tier { get; set; } = null!;

    public int? OwnerEmployeeId { get; set; }

    public string? OwnerName { get; set; }

    public int? AssignedEmployeeId { get; set; }

    public string? AssignedName { get; set; }

    public string Status { get; set; } = null!;

    public DateTime OpenedTime { get; set; }

    public DateTime? LastMessageTime { get; set; }

    public DateTime? LastCustomerMessageTime { get; set; }

    public DateTime? FirstResponseTime { get; set; }

    public byte EscalationLevel { get; set; }

    public DateTime? ClosedTime { get; set; }

    public string? LastMessagePreview { get; set; }

    public string? LastSenderType { get; set; }

    public int? WaitingMinutes { get; set; }

    public int IsSlaBreached { get; set; }

    public int IsAwaitingReply { get; set; }

    public int FirstResponseHours { get; set; }

    public int EscalateHours { get; set; }
}
