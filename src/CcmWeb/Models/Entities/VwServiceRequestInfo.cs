using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class VwServiceRequestInfo
{
    public int RequestId { get; set; }

    public int CustomerId { get; set; }

    public string CustomerName { get; set; } = null!;

    public int ServiceTypeId { get; set; }

    public string TypeName { get; set; } = null!;

    public int? ContractId { get; set; }

    public string Title { get; set; } = null!;

    public string? Content { get; set; }

    public byte Priority { get; set; }

    public string Status { get; set; } = null!;

    public DateTime CreatedTime { get; set; }

    public int? AssignedEmployeeId { get; set; }

    public string? AssigneeName { get; set; }

    public DateOnly? CompletedDate { get; set; }

    public string? Response { get; set; }
}
