using CcmWeb.Helpers;
using CcmWeb.Models.EF;
using CcmWeb.Models.Entities;
using CcmWeb.Models.ViewModels;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CcmWeb.Services;

/// <summary>
/// Reads and writes the company's receiving accounts. The default flag is switched inside a
/// transaction because <c>UX_CompanyBankAccount_Default</c> allows only one default at a time, so the
/// clear must commit together with the set.
/// </summary>
public sealed class PaymentSettingsService(
    ApplicationDbContext db,
    ILogger<PaymentSettingsService> logger) : IPaymentSettingsService
{
    public async Task<PaymentSettingsViewModel> GetAsync(CancellationToken ct = default)
    {
        var banks = await db.Banks.AsNoTracking()
            .Where(b => b.IsActive)
            .OrderBy(b => b.ShortName)
            .Select(b => new BankOption(b.BankBin, b.BankName, b.ShortName))
            .ToListAsync(ct);

        var accounts = await db.CompanyBankAccounts.AsNoTracking()
            .OrderByDescending(a => a.IsDefault)
            .ThenByDescending(a => a.IsActive)
            .ThenBy(a => a.AccountHolder)
            .Select(a => new CompanyBankAccountRow(
                a.AccountId, a.BankBin, a.BankBinNavigation.BankName, a.BankBinNavigation.ShortName,
                a.AccountNumber, a.AccountHolder, a.IsDefault, a.IsActive))
            .ToListAsync(ct);

        return new PaymentSettingsViewModel { Banks = banks, Accounts = accounts };
    }

    public async Task<CompanyBankInfo?> GetDefaultAccountAsync(CancellationToken ct = default) =>
        await db.CompanyBankAccounts.AsNoTracking()
            .Where(a => a.IsActive && a.IsDefault)
            .Select(a => new CompanyBankInfo(
                a.BankBin, a.BankBinNavigation.BankName, a.BankBinNavigation.ShortName,
                a.AccountNumber, a.AccountHolder))
            .FirstOrDefaultAsync(ct);

    public async Task<int> CreateAsync(CompanyBankAccountForm form, CancellationToken ct = default)
    {
        await EnsureBankExistsAsync(form.BankBin, ct);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            if (form.IsDefault) await ClearDefaultAsync(ct);

            var account = new CompanyBankAccount
            {
                BankBin = form.BankBin,
                AccountNumber = form.AccountNumber.Trim(),
                AccountHolder = form.AccountHolder.Trim(),
                IsDefault = form.IsDefault,
                IsActive = true,
            };
            db.CompanyBankAccounts.Add(account);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return account.AccountId;
        }
        catch (Exception ex) when (ex is SqlException or DbUpdateException)
        {
            await transaction.RollbackAsync(ct);
            logger.LogWarning(ex, "Creating a company bank account failed.");
            throw new BusinessException(TranslateDuplicate(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task UpdateAsync(int accountId, CompanyBankAccountForm form, CancellationToken ct = default)
    {
        await EnsureBankExistsAsync(form.BankBin, ct);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var account = await db.CompanyBankAccounts.FirstOrDefaultAsync(a => a.AccountId == accountId, ct)
                ?? throw new BusinessException("Error_BankAccountNotFound");

            if (form.IsDefault && !account.IsActive)
                throw new BusinessException("Error_BankAccountInactive");
            if (form.IsDefault) await ClearDefaultAsync(ct);

            account.BankBin = form.BankBin;
            account.AccountNumber = form.AccountNumber.Trim();
            account.AccountHolder = form.AccountHolder.Trim();
            account.IsDefault = form.IsDefault;

            // ClearDefaultAsync runs raw SQL, so the tracked entity may still hold the old value and
            // EF would see no change; force the flag to be written when it must stay set.
            if (form.IsDefault) db.Entry(account).Property(a => a.IsDefault).IsModified = true;

            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (Exception ex) when (ex is SqlException or DbUpdateException)
        {
            await transaction.RollbackAsync(ct);
            logger.LogWarning(ex, "Updating company bank account {AccountID} failed.", accountId);
            throw new BusinessException(TranslateDuplicate(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task SetDefaultAsync(int accountId, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var account = await db.CompanyBankAccounts.FirstOrDefaultAsync(a => a.AccountId == accountId, ct)
            ?? throw new BusinessException("Error_BankAccountNotFound");
        if (!account.IsActive) throw new BusinessException("Error_BankAccountInactive");

        await ClearDefaultAsync(ct);
        account.IsDefault = true;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public async Task SetActiveAsync(int accountId, bool isActive, CancellationToken ct = default)
    {
        var account = await db.CompanyBankAccounts.FirstOrDefaultAsync(a => a.AccountId == accountId, ct)
            ?? throw new BusinessException("Error_BankAccountNotFound");

        // An invoice needs an active default; locking the only one would silently block issuing.
        if (!isActive && account.IsDefault)
            throw new BusinessException("Error_BankDefaultInUse");

        account.IsActive = isActive;
        await db.SaveChangesAsync(ct);
    }

    private async Task ClearDefaultAsync(CancellationToken ct)
    {
        await db.CompanyBankAccounts
            .Where(a => a.IsDefault)
            .ExecuteUpdateAsync(set => set.SetProperty(a => a.IsDefault, false), ct);
    }

    private async Task EnsureBankExistsAsync(string bankBin, CancellationToken ct)
    {
        var exists = await db.Banks.AsNoTracking()
            .AnyAsync(b => b.BankBin == bankBin && b.IsActive, ct);
        if (!exists) throw new BusinessException("Error_BankNotFound");
    }

    /// <summary>A duplicate (bank, number) arrives as unique-index error 2601/2627 or CHECK 547.</summary>
    private static string? TranslateDuplicate(Exception ex)
    {
        if (ex is DbUpdateException { InnerException: SqlException inner }) return ParseSql(inner);
        if (ex is SqlException sql) return ParseSql(sql);
        return null;

        static string? ParseSql(SqlException sql) => sql.Number switch
        {
            2601 or 2627 => "Error_DuplicateData",
            547 => "Error_BankAccountNumberInvalid",
            _ => null,
        };
    }
}
