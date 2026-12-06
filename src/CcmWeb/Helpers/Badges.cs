namespace CcmWeb.Helpers;

/// <summary>
/// The colour a badge carries for a coded database value (design.md 2.2). The text always comes from
/// the resource files through <c>L.Label(group, code)</c>; this class only decides the colour, and a
/// status is never shown by colour alone.
/// </summary>
public static class Badges
{
    /// <summary>Customer tier: Standard, Silver, Gold, Diamond.</summary>
    public static string ForTier(string? tier) => tier switch
    {
        WorkConstants.CustomerTiers.Silver => "g-silver",
        WorkConstants.CustomerTiers.Gold => "g-gold",
        WorkConstants.CustomerTiers.Diamond => "g-diamond",
        _ => "g-standard"
    };

    /// <summary>Contract status, from <c>CHK_Contract_Status</c>.</summary>
    public static string ForContractStatus(string? status) => status switch
    {
        WorkConstants.ContractStatus.Active => "b-success",
        WorkConstants.ContractStatus.Sent => "b-info",
        WorkConstants.ContractStatus.AwaitingPayment => "b-warning",
        WorkConstants.ContractStatus.PaymentSubmitted => "b-warning",
        WorkConstants.ContractStatus.Rejected => "b-danger",
        WorkConstants.ContractStatus.Cancelled => "b-danger",
        _ => "b-neutral"
    };

    /// <summary>Invoice status, from <c>CHK_Invoice_Status</c>.</summary>
    public static string ForInvoiceStatus(string? status) => status switch
    {
        WorkConstants.InvoiceStatus.Paid => "b-success",
        WorkConstants.InvoiceStatus.Issued => "b-info",
        _ => "b-neutral"
    };

    /// <summary>Payment status, from <c>CHK_Payment_Status</c>.</summary>
    public static string ForPaymentStatus(string? status) => status switch
    {
        WorkConstants.PaymentStatus.Confirmed => "b-success",
        WorkConstants.PaymentStatus.Submitted => "b-warning",
        WorkConstants.PaymentStatus.Rejected => "b-danger",
        _ => "b-neutral"
    };

    /// <summary>Feedback priority: 1 High, 2 Medium, 3 Low.</summary>
    public static string ForPriority(byte priority) => priority switch
    {
        1 => "b-danger",
        2 => "b-warning",
        _ => "b-neutral"
    };

    /// <summary>Feedback status, from <c>CHK_Feedback_Status</c>.</summary>
    public static string ForFeedbackStatus(string? status) => status switch
    {
        "New" => "b-info",
        "InProgress" => "b-warning",
        "Resolved" => "b-success",
        "Closed" => "b-neutral",
        _ => "b-neutral"
    };

    /// <summary>Service request status, from <c>CHK_ServiceRequest_Status</c>.</summary>
    public static string ForServiceRequestStatus(string? status) => status switch
    {
        WorkConstants.ServiceRequestStatus.New => "b-info",
        WorkConstants.ServiceRequestStatus.InProgress => "b-warning",
        WorkConstants.ServiceRequestStatus.Completed => "b-success",
        WorkConstants.ServiceRequestStatus.Cancelled => "b-neutral",
        _ => "b-neutral"
    };

    /// <summary>Care schedule: Overdue, Today, Upcoming (<c>vw_CareSchedule</c>).</summary>
    public static string ForScheduleStatus(string? status) => status switch
    {
        WorkConstants.ScheduleStatus.Overdue => "b-danger",
        WorkConstants.ScheduleStatus.Today => "b-warning",
        WorkConstants.ScheduleStatus.Upcoming => "b-info",
        _ => "b-neutral"
    };

    /// <summary>The soft-delete state of a customer: still cared for, or put aside.</summary>
    public static string ForActive(bool isActive) => isActive ? "b-success" : "b-neutral";

    /// <summary>An account that can sign in, or one a Manager has locked.</summary>
    public static string ForAccountState(bool isActive) => isActive ? "b-success" : "b-danger";

    /// <summary>The action of an <c>AUDIT_LOG</c> row. A delete and a status change stand out.</summary>
    public static string ForAuditAction(string? action) => action switch
    {
        "Insert" => "b-info",
        "Update" => "b-neutral",
        "Assign" => "b-warning",
        "StatusChange" => "b-warning",
        "Delete" => "b-danger",
        _ => "b-neutral"
    };

    /// <summary>Care task status: Planned, Done, Cancelled.</summary>
    public static string ForCareStatus(string? status) => status switch
    {
        WorkConstants.CareStatus.Planned => "b-info",
        WorkConstants.CareStatus.Done => "b-success",
        WorkConstants.CareStatus.Cancelled => "b-danger",
        _ => "b-neutral"
    };

    /// <summary>Customer health band from vw_CustomerHealth.</summary>
    public static string ForHealth(string? status) => status switch
    {
        WorkConstants.CustomerHealth.Good => "b-success",
        WorkConstants.CustomerHealth.Watch => "b-warning",
        WorkConstants.CustomerHealth.AtRisk => "b-danger",
        _ => "b-neutral"
    };

    /// <summary>Contact person role.</summary>
    public static string ForContactRole(string? role) => role switch
    {
        "Decision" => "b-info",
        "Technical" => "b-success",
        "Accounting" => "b-warning",
        _ => "b-neutral"
    };
}
