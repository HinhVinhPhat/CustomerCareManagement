using System.ComponentModel.DataAnnotations;

namespace CcmWeb.Models.ViewModels;

/// <summary>A bank the company may open a receiving account at (<c>BANK</c>, NAPAS BIN).</summary>
public sealed record BankOption(string BankBin, string BankName, string ShortName);

/// <summary>One receiving account row on <c>/settings/payment</c> with its bank labels.</summary>
public sealed record CompanyBankAccountRow(
    int AccountId,
    string BankBin,
    string BankName,
    string ShortName,
    string AccountNumber,
    string AccountHolder,
    bool IsDefault,
    bool IsActive);

/// <summary>The payment settings page (design.md 6.12): the bank catalogue and the company accounts.</summary>
public sealed class PaymentSettingsViewModel
{
    public IReadOnlyList<BankOption> Banks { get; init; } = [];
    public IReadOnlyList<CompanyBankAccountRow> Accounts { get; init; } = [];
    public string? ErrorKey { get; init; }

    /// <summary>True when at least one active account is the default, so an invoice can be issued.</summary>
    public bool HasActiveDefault => Accounts.Any(a => a.IsActive && a.IsDefault);
}

/// <summary>The add/edit form of a company receiving account; mirrors <c>CHK_CompanyBankAccount_Number</c>.</summary>
public sealed class CompanyBankAccountForm
{
    [Required(ErrorMessage = "Validation_PaymentBankRequired")]
    public string BankBin { get; init; } = string.Empty;

    [Required(ErrorMessage = "Validation_PaymentAccountNumberRequired")]
    [RegularExpression("^[0-9]{6,20}$", ErrorMessage = "Validation_PaymentAccountNumberInvalid")]
    public string AccountNumber { get; init; } = string.Empty;

    [Required(ErrorMessage = "Validation_PaymentAccountHolderRequired")]
    [StringLength(100, ErrorMessage = "Validation_PaymentAccountHolderTooLong")]
    public string AccountHolder { get; init; } = string.Empty;

    public bool IsDefault { get; init; }
}

/// <summary>The bank an invoice QR points at, as the page prints it in words too.</summary>
public sealed record CompanyBankInfo(
    string BankBin,
    string BankName,
    string ShortName,
    string AccountNumber,
    string AccountHolder);

/// <summary>The invoice + QR page of one contract (design.md 6.10).</summary>
public sealed class InvoicePageViewModel
{
    public required int ContractId { get; init; }
    public required ContractInvoiceRow Invoice { get; init; }
    public required string CustomerName { get; init; }
    public CompanyBankInfo? Bank { get; init; }

    /// <summary>The EMVCo string drawn as a QR; null when no default bank account is configured.</summary>
    public string? QrPayload { get; init; }

    public bool CanDecidePayment { get; init; }

    public bool HasOpenPayment =>
        Invoice.PaymentStatus == Helpers.WorkConstants.PaymentStatus.Submitted;
}
