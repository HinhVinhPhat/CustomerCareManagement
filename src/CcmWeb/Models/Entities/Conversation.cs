using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class Conversation
{
    public int ConversationId { get; set; }

    public int CustomerId { get; set; }

    public int? AssignedEmployeeId { get; set; }

    public string Status { get; set; } = null!;

    public DateTime OpenedTime { get; set; }

    public DateTime? LastMessageTime { get; set; }

    public DateTime? LastCustomerMessageTime { get; set; }

    public DateTime? FirstResponseTime { get; set; }

    public byte EscalationLevel { get; set; }

    public DateTime? ClosedTime { get; set; }

    public int? ClosedByEmployeeId { get; set; }

    public virtual Employee? AssignedEmployee { get; set; }

    public virtual Employee? ClosedByEmployee { get; set; }

    public virtual Customer Customer { get; set; } = null!;

    public virtual ICollection<Message> Messages { get; set; } = new List<Message>();
}
