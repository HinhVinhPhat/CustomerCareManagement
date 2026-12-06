using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class Message
{
    public long MessageId { get; set; }

    public int ConversationId { get; set; }

    public string SenderType { get; set; } = null!;

    public int? SenderCustomerId { get; set; }

    public int? SenderEmployeeId { get; set; }

    public string Body { get; set; } = null!;

    public DateTime SentTime { get; set; }

    public DateTime? ReadTime { get; set; }

    public virtual Conversation Conversation { get; set; } = null!;

    public virtual Customer? SenderCustomer { get; set; }

    public virtual Employee? SenderEmployee { get; set; }
}
