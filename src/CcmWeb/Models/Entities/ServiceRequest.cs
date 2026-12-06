using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class ServiceRequest
{
    public int RequestId { get; set; }

    public int CustomerId { get; set; }

    public int ServiceTypeId { get; set; }

    public int? ContractId { get; set; }

    public string Title { get; set; } = null!;

    public string? Content { get; set; }

    public byte Priority { get; set; }

    public string Status { get; set; } = null!;

    public DateTime CreatedTime { get; set; }

    public int? AssignedEmployeeId { get; set; }

    public DateOnly? CompletedDate { get; set; }

    public string? Response { get; set; }

    public virtual Employee? AssignedEmployee { get; set; }

    public virtual Contract? Contract { get; set; }

    public virtual Customer Customer { get; set; } = null!;

    public virtual CustomerSurvey? CustomerSurvey { get; set; }

    public virtual ICollection<Feedback> Feedbacks { get; set; } = new List<Feedback>();

    public virtual ServiceType ServiceType { get; set; } = null!;
}
