using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class VwInvoiceInfo
{
    public int InvoiceId { get; set; }

    public string InvoiceNo { get; set; } = null!;

    public int ContractId { get; set; }

    public int CustomerId { get; set; }

    public string CustomerName { get; set; } = null!;

    public string? CustomerEmail { get; set; }

    public DateOnly IssuedDate { get; set; }

    public DateOnly DueDate { get; set; }

    public decimal SubTotal { get; set; }

    public decimal TaxAmount { get; set; }

    public decimal TotalAmount { get; set; }

    public string Status { get; set; } = null!;

    public string? Note { get; set; }

    public int? IssuedByEmployeeId { get; set; }

    public int? PaymentId { get; set; }

    public string? PaymentStatus { get; set; }

    public DateTime? SubmittedTime { get; set; }

    public string? ProofFileName { get; set; }

    public string? RejectReason { get; set; }
}
