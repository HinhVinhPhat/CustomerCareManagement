using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class Contract
{
    public int ContractId { get; set; }

    public int CustomerId { get; set; }

    public int EmployeeId { get; set; }

    public DateOnly SignDate { get; set; }

    public DateOnly EndDate { get; set; }

    public decimal SubTotal { get; set; }

    public decimal TaxAmount { get; set; }

    public decimal TotalValue { get; set; }

    public string Status { get; set; } = null!;

    public DateOnly? SentDate { get; set; }

    public DateOnly? RespondedDate { get; set; }

    public string? RejectReason { get; set; }

    public DateOnly? CompletedDate { get; set; }

    public string? Note { get; set; }

    public virtual ICollection<Care> Cares { get; set; } = new List<Care>();

    public virtual ICollection<Contact> Contacts { get; set; } = new List<Contact>();

    public virtual ICollection<ContractDetail> ContractDetails { get; set; } = new List<ContractDetail>();

    public virtual ICollection<ContractEvent> ContractEvents { get; set; } = new List<ContractEvent>();

    public virtual Customer Customer { get; set; } = null!;

    public virtual Employee Employee { get; set; } = null!;

    public virtual Invoice? Invoice { get; set; }

    public virtual ICollection<ServiceRequest> ServiceRequests { get; set; } = new List<ServiceRequest>();
}
