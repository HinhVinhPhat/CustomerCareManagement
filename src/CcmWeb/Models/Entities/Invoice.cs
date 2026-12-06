using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class Invoice
{
    public int InvoiceId { get; set; }

    public string InvoiceNo { get; set; } = null!;

    public int ContractId { get; set; }

    public DateOnly IssuedDate { get; set; }

    public DateOnly DueDate { get; set; }

    public decimal SubTotal { get; set; }

    public decimal TaxAmount { get; set; }

    public decimal TotalAmount { get; set; }

    public string Status { get; set; } = null!;

    public string? Note { get; set; }

    public int? IssuedByEmployeeId { get; set; }

    public virtual Contract Contract { get; set; } = null!;

    public virtual Employee? IssuedByEmployee { get; set; }

    public virtual ICollection<Payment> Payments { get; set; } = new List<Payment>();
}
