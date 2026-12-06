using System.Text.Json;
using CcmWeb.Models.ViewModels;

namespace CcmWeb.Helpers;

/// <summary>
/// The rules of a contract that do not need a database call (design.md 6.7, 6.8): which action a
/// status allows, and the JSON shape <c>sp_AddContract</c> expects. Kept here, free of EF, so the
/// controller, the view and the tests all read the same rule instead of repeating a status check.
/// </summary>
public static class ContractRules
{
    /// <summary>"Expiring soon" means a contract whose end date is inside this window (<c>vw_ExpiringContract</c>).</summary>
    public const int ExpiringSoonDays = 30;

    /// <summary>A "Draft" contract can be sent to the customer (<c>sp_SendContract</c>).</summary>
    public static bool CanSend(string? status) => status == WorkConstants.ContractStatus.Draft;

    /// <summary>An accepted ("AwaitingPayment") contract can be invoiced (<c>sp_IssueInvoice</c>).</summary>
    public static bool CanIssueInvoice(string? status) =>
        status == WorkConstants.ContractStatus.AwaitingPayment;

    /// <summary>A submitted payment is confirmed or rejected by a Manager.</summary>
    public static bool CanDecidePayment(string? status) =>
        status == WorkConstants.ContractStatus.PaymentSubmitted;

    /// <summary>An "Active" or "Expired" contract can be renewed (<c>sp_RenewContract</c>).</summary>
    public static bool CanRenew(string? status) =>
        status is WorkConstants.ContractStatus.Active or WorkConstants.ContractStatus.Expired;

    /// <summary>Cancel while the contract is still on its way to completion (requirements.md 3).</summary>
    public static bool CanCancel(string? status) =>
        status is not null && WorkConstants.ContractStatus.Cancellable.Contains(status);

    /// <summary>No action at all: a cancelled or rejected contract is final, a finished one only expires.</summary>
    public static bool HasAnyAction(string? status) =>
        CanSend(status) || CanIssueInvoice(status) || CanDecidePayment(status)
        || CanRenew(status) || CanCancel(status);

    /// <summary>
    /// Reads the hidden <c>LinesJson</c> field. A hand-written or truncated value is treated as "no
    /// lines" so the user sees the same message as an empty form, instead of an exception. Property
    /// names are matched without case because the same JSON shape is written back for the procedure
    /// as <c>ProductID</c> and posted by the page as <c>ProductId</c>.
    /// </summary>
    public static IReadOnlyList<ContractLineInput> ParseLines(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Trim() == "[]") return [];

        try
        {
            return JsonSerializer.Deserialize<List<ContractLineInput>>(json, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>The same product may appear only once in a contract (<c>sp_AddContract</c>, 50009).</summary>
    public static bool HasDuplicateProduct(IEnumerable<ContractLineInput> lines) =>
        lines.Select(line => line.ProductId).Distinct().Count() != lines.Count();

    /// <summary>
    /// The exact shape <c>sp_AddContract</c> reads with <c>OPENJSON ... WITH</c>: an array of objects
    /// whose properties are <c>ProductID</c>, <c>Quantity</c> and <c>UnitPrice</c>. A null unit price
    /// lets the procedure fall back to the catalogue price, so it is sent as null rather than 0.
    /// </summary>
    public static string BuildDetailJson(IEnumerable<ContractLineInput> lines) =>
        JsonSerializer.Serialize(lines.Select(line => new
        {
            ProductID = line.ProductId,
            Quantity = line.Quantity,
            UnitPrice = line.UnitPrice,
        }));
}
