using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class Contact
{
    public int ContactId { get; set; }

    public int CustomerId { get; set; }

    public int EmployeeId { get; set; }

    public DateTime ContactTime { get; set; }

    public string Channel { get; set; } = null!;

    public string? Content { get; set; }

    public string? Result { get; set; }

    public string Direction { get; set; } = null!;

    public int? CareId { get; set; }

    public int? ContractId { get; set; }

    public int? FeedbackId { get; set; }

    public int? ContactPersonId { get; set; }

    public virtual Care? Care { get; set; }

    public virtual CustomerContactPerson? ContactPerson { get; set; }

    public virtual Contract? Contract { get; set; }

    public virtual Customer Customer { get; set; } = null!;

    public virtual Employee Employee { get; set; } = null!;

    public virtual Feedback? Feedback { get; set; }
}
