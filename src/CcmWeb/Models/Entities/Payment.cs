using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class Payment
{
    public int PaymentId { get; set; }

    public int InvoiceId { get; set; }

    public decimal Amount { get; set; }

    public string Method { get; set; } = null!;

    public string? Reference { get; set; }

    public string? ProofFilePath { get; set; }

    public string? ProofFileName { get; set; }

    public DateTime SubmittedTime { get; set; }

    public string Status { get; set; } = null!;

    public int? ConfirmedByEmployeeId { get; set; }

    public DateTime? ConfirmedTime { get; set; }

    public string? RejectReason { get; set; }

    public virtual Employee? ConfirmedByEmployee { get; set; }

    public virtual Invoice Invoice { get; set; } = null!;
}
