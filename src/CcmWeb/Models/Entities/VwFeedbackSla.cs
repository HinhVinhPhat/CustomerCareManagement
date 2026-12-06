using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class VwFeedbackSla
{
    public int FeedbackId { get; set; }

    public int CustomerId { get; set; }

    public string CustomerName { get; set; } = null!;

    public byte Priority { get; set; }

    public string FeedbackStatus { get; set; } = null!;

    public int? EmployeeId { get; set; }

    public string? FullName { get; set; }

    public DateTime CreatedTime { get; set; }

    public DateOnly? DueDate { get; set; }

    public DateTime? FirstResponseTime { get; set; }

    public byte EscalationLevel { get; set; }

    public DateTime? FirstResponseDueTime { get; set; }

    public int FirstResponseBreached { get; set; }

    public int IsOverdue { get; set; }

    public int? HoursUntilDue { get; set; }
}
