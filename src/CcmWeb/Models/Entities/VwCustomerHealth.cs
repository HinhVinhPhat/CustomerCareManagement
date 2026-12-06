using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class VwCustomerHealth
{
    public int CustomerId { get; set; }

    public string CustomerName { get; set; } = null!;

    public string Tier { get; set; } = null!;

    public int? OwnerEmployeeId { get; set; }

    public int RecencyPart { get; set; }

    public int? SatisfactionPart { get; set; }

    public int? FeedbackPart { get; set; }

    public int ContractPart { get; set; }

    public int? HealthScore { get; set; }

    public string HealthStatus { get; set; } = null!;
}
