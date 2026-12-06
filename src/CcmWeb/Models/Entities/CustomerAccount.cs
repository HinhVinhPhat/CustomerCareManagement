using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class CustomerAccount
{
    public int CustomerAccountId { get; set; }

    public int CustomerId { get; set; }

    public string Username { get; set; } = null!;

    public string PasswordHash { get; set; } = null!;

    public string Email { get; set; } = null!;

    public bool IsApproved { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedDate { get; set; }

    public int? ApprovedByEmployeeId { get; set; }

    public DateTime? ApprovedDate { get; set; }

    public string? RejectReason { get; set; }

    public DateTime? LastLoginTime { get; set; }

    public virtual Employee? ApprovedByEmployee { get; set; }

    public virtual Customer Customer { get; set; } = null!;
}
