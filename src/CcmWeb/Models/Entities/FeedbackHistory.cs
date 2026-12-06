using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class FeedbackHistory
{
    public long HistoryId { get; set; }

    public int FeedbackId { get; set; }

    public string? OldStatus { get; set; }

    public string NewStatus { get; set; } = null!;

    public int? OldEmployeeId { get; set; }

    public int? NewEmployeeId { get; set; }

    public int? ChangedByEmployeeId { get; set; }

    public DateTime ChangedTime { get; set; }

    public string? Note { get; set; }

    public virtual Employee? ChangedByEmployee { get; set; }

    public virtual Feedback Feedback { get; set; } = null!;
}
