using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class Feedback
{
    public int FeedbackId { get; set; }

    public int CustomerId { get; set; }

    public int? EmployeeId { get; set; }

    public int? ServiceRequestId { get; set; }

    public DateTime CreatedTime { get; set; }

    public string FeedbackType { get; set; } = null!;

    public string? Content { get; set; }

    public byte Priority { get; set; }

    public string FeedbackStatus { get; set; } = null!;

    public DateOnly? DueDate { get; set; }

    public DateOnly? ResolvedDate { get; set; }

    public string? Note { get; set; }

    public string? Channel { get; set; }

    public DateTime? FirstResponseTime { get; set; }

    public byte EscalationLevel { get; set; }

    public virtual ICollection<Care> Cares { get; set; } = new List<Care>();

    public virtual ICollection<Contact> Contacts { get; set; } = new List<Contact>();

    public virtual Customer Customer { get; set; } = null!;

    public virtual CustomerSurvey? CustomerSurvey { get; set; }

    public virtual Employee? Employee { get; set; }

    public virtual ICollection<FeedbackHistory> FeedbackHistories { get; set; } = new List<FeedbackHistory>();

    public virtual SlaPolicy PriorityNavigation { get; set; } = null!;

    public virtual ServiceRequest? ServiceRequest { get; set; }
}
