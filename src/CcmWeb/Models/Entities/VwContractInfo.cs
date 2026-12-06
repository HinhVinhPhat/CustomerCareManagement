using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class VwContractInfo
{
    public int ContractId { get; set; }

    public int CustomerId { get; set; }

    public string CustomerName { get; set; } = null!;

    public string? CustomerEmail { get; set; }

    public int EmployeeId { get; set; }

    public string FullName { get; set; } = null!;

    public string? DepartmentName { get; set; }

    public DateOnly SignDate { get; set; }

    public DateOnly EndDate { get; set; }

    public int? DaysRemaining { get; set; }

    public decimal SubTotal { get; set; }

    public decimal TaxAmount { get; set; }

    public decimal TotalValue { get; set; }

    public string Status { get; set; } = null!;

    public string? Note { get; set; }

    public DateOnly? SentDate { get; set; }

    public DateOnly? RespondedDate { get; set; }

    public string? RejectReason { get; set; }

    public DateOnly? CompletedDate { get; set; }
}
