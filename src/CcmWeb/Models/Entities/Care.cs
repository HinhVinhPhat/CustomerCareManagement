using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class Care
{
    public int CareId { get; set; }

    public int CustomerId { get; set; }

    public int? EmployeeId { get; set; }

    public DateOnly? CareDate { get; set; }

    public string CareType { get; set; } = null!;

    public string? Content { get; set; }

    public string? Result { get; set; }

    public byte? SatisfactionScore { get; set; }

    public DateOnly? NextAppointmentDate { get; set; }

    public string Status { get; set; } = null!;

    public int? AssignedEmployeeId { get; set; }

    public DateOnly? ScheduledDate { get; set; }

    public int? ContractId { get; set; }

    public int? FeedbackId { get; set; }

    public int? ContactPersonId { get; set; }

    public int? RuleId { get; set; }

    public string? SourceKey { get; set; }

    public string? CancelReason { get; set; }

    public virtual Employee? AssignedEmployee { get; set; }

    public virtual CareType CareTypeNavigation { get; set; } = null!;

    public virtual CustomerContactPerson? ContactPerson { get; set; }

    public virtual ICollection<Contact> Contacts { get; set; } = new List<Contact>();

    public virtual Contract? Contract { get; set; }

    public virtual Customer Customer { get; set; } = null!;

    public virtual CustomerSurvey? CustomerSurvey { get; set; }

    public virtual Employee? Employee { get; set; }

    public virtual Feedback? Feedback { get; set; }

    public virtual CareRule? Rule { get; set; }
}
