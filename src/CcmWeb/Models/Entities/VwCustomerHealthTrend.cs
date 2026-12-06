using System;

namespace CcmWeb.Models.Entities;

/// <summary>
/// The live care score plus its trend against the latest snapshot taken before today (file 08).
/// <c>ScoreChange</c> is NULL while the customer has no earlier snapshot.
/// </summary>
public partial class VwCustomerHealthTrend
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

    public DateOnly? LastSnapshotDate { get; set; }

    public DateOnly? PreviousSnapshotDate { get; set; }

    public int? PreviousScore { get; set; }

    public int? ScoreChange { get; set; }
}
