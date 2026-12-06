using System;

namespace CcmWeb.Models.Entities;

/// <summary>
/// One customer's care score on one day (file 08). Written only by <c>sp_SnapshotCustomerHealth</c>;
/// the live score stays in <c>vw_CustomerHealth</c>. The unique key is (CustomerID, SnapshotDate).
/// </summary>
public partial class CustomerHealthSnapshot
{
    public int SnapshotId { get; set; }

    public int CustomerId { get; set; }

    public DateOnly SnapshotDate { get; set; }

    public int HealthScore { get; set; }

    public string HealthStatus { get; set; } = null!;

    public int RecencyPart { get; set; }

    public int SatisfactionPart { get; set; }

    public int FeedbackPart { get; set; }

    public int ContractPart { get; set; }

    public DateTime CreatedTime { get; set; }

    public virtual Customer Customer { get; set; } = null!;
}
