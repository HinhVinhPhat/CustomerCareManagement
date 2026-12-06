using CcmWeb.Models.ViewModels;

namespace CcmWeb.Services;

/// <summary>
/// The company's receiving bank accounts (<c>BANK</c>, <c>COMPANY_BANK_ACCOUNT</c>). Exactly one
/// active account is the default that invoices point their QR at.
/// </summary>
public interface IPaymentSettingsService
{
    Task<PaymentSettingsViewModel> GetAsync(CancellationToken ct = default);

    Task<CompanyBankInfo?> GetDefaultAccountAsync(CancellationToken ct = default);

    Task<int> CreateAsync(CompanyBankAccountForm form, CancellationToken ct = default);

    Task UpdateAsync(int accountId, CompanyBankAccountForm form, CancellationToken ct = default);

    Task SetDefaultAsync(int accountId, CancellationToken ct = default);

    Task SetActiveAsync(int accountId, bool isActive, CancellationToken ct = default);
}
