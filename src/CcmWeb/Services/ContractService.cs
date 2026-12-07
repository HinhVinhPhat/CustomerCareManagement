using CcmWeb.Helpers;
using CcmWeb.Models.EF;
using CcmWeb.Models.Entities;
using CcmWeb.Models.ViewModels;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CcmWeb.Services;

/// <summary>
/// The contract screens (design.md 6.6-6.8). Every write goes through <c>sp_AddContract</c>,
/// <c>sp_SignContract</c>, <c>sp_RenewContract</c> and <c>sp_CancelContract</c>; the trigger owns
/// <c>TotalValue</c> and the customer tier, so the application never writes either.
/// </summary>
public sealed class ContractService(ApplicationDbContext db, ILogger<ContractService> logger) : IContractService
{
    public async Task<ContractSearchResult> SearchAsync(ContractFilter filter, CancellationToken ct = default)
    {
        var rows = await db.VwContractInfos.AsNoTracking().ToListAsync(ct);

        IEnumerable<VwContractInfo> query = rows;

        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            // The list is where "see all" of the global search lands (M16), so it matches the note as
            // well as the customer name; a contract number typed alone still matches nothing here.
            var q = filter.Q.Trim();
            query = query.Where(v => v.CustomerName.Contains(q, StringComparison.OrdinalIgnoreCase)
                                  || (v.Note != null && v.Note.Contains(q, StringComparison.OrdinalIgnoreCase)));
        }

        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            query = query.Where(v => v.Status == filter.Status);
        }

        if (filter.Staff is { } staff)
        {
            query = query.Where(v => v.EmployeeId == staff);
        }

        if (filter.From is { } from)
        {
            query = query.Where(v => v.SignDate >= from);
        }

        if (filter.To is { } to)
        {
            query = query.Where(v => v.SignDate <= to);
        }

        if (filter.Expiring)
        {
            var expiringIds = await db.VwExpiringContracts.AsNoTracking()
                .Select(v => v.ContractId).ToListAsync(ct);
            var set = expiringIds.ToHashSet();
            query = query.Where(v => set.Contains(v.ContractId));
        }

        // Sort
        query = (filter.Sort, filter.Desc) switch
        {
            (ContractFilter.SortByCustomerName, false) => query.OrderBy(v => v.CustomerName).ThenBy(v => v.ContractId),
            (ContractFilter.SortByCustomerName, true) => query.OrderByDescending(v => v.CustomerName).ThenByDescending(v => v.ContractId),
            (ContractFilter.SortByEndDate, false) => query.OrderBy(v => v.EndDate).ThenBy(v => v.ContractId),
            (ContractFilter.SortByEndDate, true) => query.OrderByDescending(v => v.EndDate).ThenByDescending(v => v.ContractId),
            (ContractFilter.SortByTotalValue, false) => query.OrderBy(v => v.TotalValue).ThenBy(v => v.ContractId),
            (ContractFilter.SortByTotalValue, true) => query.OrderByDescending(v => v.TotalValue).ThenByDescending(v => v.ContractId),
            (_, true) => query.OrderByDescending(v => v.SignDate).ThenByDescending(v => v.ContractId),
            _ => query.OrderBy(v => v.SignDate).ThenBy(v => v.ContractId),
        };

        var totalRows = query.Count();

        var page = query
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(v => new ContractListRow(
                v.ContractId, v.CustomerId, v.CustomerName, v.EmployeeId, v.FullName,
                v.SignDate, v.EndDate, v.DaysRemaining, v.TotalValue, v.Status, v.Note))
            .ToList();

        return new ContractSearchResult(page, totalRows);
    }

    public async Task<ContractDetailViewModel?> GetDetailAsync(int contractId, CancellationToken ct = default)
    {
        var info = await db.VwContractInfos.AsNoTracking()
            .FirstOrDefaultAsync(v => v.ContractId == contractId, ct);

        if (info is null) return null;

        var lines = await db.VwContractDetails.AsNoTracking()
            .Where(v => v.ContractId == contractId)
            .OrderBy(v => v.ProductId)
            .Select(v => new ContractLineRow(
                v.ProductId, v.ProductName, v.ProductType, v.Quantity, v.UnitPrice,
                v.TaxRate, v.LineSubTotal ?? 0m, v.LineTaxAmount ?? 0m, v.LineTotal ?? 0m))
            .ToListAsync(ct);

        var events = await db.ContractEvents.AsNoTracking()
            .Where(e => e.ContractId == contractId)
            .OrderByDescending(e => e.EventTime).ThenByDescending(e => e.EventId)
            .Select(e => new ContractEventRow(
                e.EventTime, e.EventType, e.ActorType,
                e.ActorEmployee != null ? e.ActorEmployee.FullName : e.ActorCustomer != null ? e.ActorCustomer.CustomerName : null,
                e.Detail))
            .ToListAsync(ct);

        var audit = await db.AuditLogs.AsNoTracking()
            .Where(a => a.TableName == "CONTRACT" && a.RecordId == contractId)
            .OrderByDescending(a => a.LogTime)
            .Select(a => new ContractAuditRow(a.LogTime, a.EmployeeId, a.Employee == null ? null : a.Employee.FullName, a.Action, a.Detail))
            .ToListAsync(ct);

        // The newest invoice plus the last payment attempt on it; needed for the confirm/reject buttons.
        var invoice = await db.VwInvoiceInfos.AsNoTracking()
            .Where(v => v.ContractId == contractId)
            .OrderByDescending(v => v.InvoiceId)
            .Select(v => new ContractInvoiceRow(
                v.InvoiceId, v.InvoiceNo, v.IssuedDate, v.DueDate,
                v.SubTotal, v.TaxAmount, v.TotalAmount, v.Status,
                v.PaymentId, v.PaymentStatus, v.SubmittedTime, v.ProofFileName, v.RejectReason))
            .FirstOrDefaultAsync(ct);

        // Attachments without the bytes: the list only needs the facts the partial view prints.
        var files = await db.ContractFiles.AsNoTracking()
            .Where(f => f.ContractId == contractId)
            .OrderByDescending(f => f.UploadedTime).ThenByDescending(f => f.FileId)
            .Select(f => new ContractFileRow(
                f.FileId, f.FileName, f.ContentType, f.FileSize,
                f.UploadedByEmployee != null ? f.UploadedByEmployee.FullName : null,
                f.UploadedTime))
            .ToListAsync(ct);

        // Suggested renew date: one year after the current end date, or 30 days from today if expired.
        var suggested = info.EndDate.AddYears(1);

        return new ContractDetailViewModel
        {
            Header = new ContractHeader(
                info.ContractId, info.CustomerId, info.CustomerName, info.EmployeeId, info.FullName,
                info.DepartmentName, info.SignDate, info.EndDate, info.DaysRemaining,
                info.SubTotal, info.TaxAmount, info.TotalValue, info.Status, info.Note,
                info.SentDate, info.RespondedDate, info.RejectReason),
            Lines = lines,
            Events = events,
            Audit = audit,
            Files = files,
            Invoice = invoice,
            SuggestedRenewDate = suggested,
        };
    }

    public async Task<int> CreateAsync(ContractFormViewModel form, CancellationToken ct = default)
    {
        // Build the JSON array the procedure expects.
        var lines = form.Lines.Count > 0 ? form.Lines : ContractRules.ParseLines(form.LinesJson);
        var json = ContractRules.BuildDetailJson(lines);

        var customerId = form.CustomerId!.Value;
        var employeeId = form.EmployeeId!.Value;
        var endDate = form.EndDate;
        var signDate = form.SignDate;
        var status = form.Status;
        var note = string.IsNullOrWhiteSpace(form.Note) ? null : form.Note.Trim();

        try
        {
            var outputParam = new SqlParameter("@ContractID", System.Data.SqlDbType.Int)
            {
                Direction = System.Data.ParameterDirection.Output,
            };

            await db.Database.ExecuteSqlRawAsync(
                "EXEC dbo.sp_AddContract @CustomerID = {0}, @EmployeeID = {1}, @EndDate = {2}, " +
                "@DetailJson = {3}, @SignDate = {4}, @Note = {5}, @Status = {6}, @ContractID = {7} OUTPUT",
                new object[] { customerId, employeeId, endDate, json, signDate!, note!, status, outputParam },
                ct);

            return (int)outputParam.Value;
        }
        catch (SqlException ex)
        {
            logger.LogError(ex, "sp_AddContract failed.");
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task SendAsync(int contractId, int? employeeId, CancellationToken ct = default)
    {
        try
        {
            await db.Database.ExecuteSqlRawAsync(
                "EXEC dbo.sp_SendContract @ContractID = {0}, @EmployeeID = {1}",
                new object[] { contractId, employeeId! },
                ct);
        }
        catch (SqlException ex)
        {
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task<int> IssueInvoiceAsync(int contractId, int? employeeId, CancellationToken ct = default)
    {
        try
        {
            var outputParam = new SqlParameter("@InvoiceID", System.Data.SqlDbType.Int)
            {
                Direction = System.Data.ParameterDirection.Output,
            };

            await db.Database.ExecuteSqlRawAsync(
                "EXEC dbo.sp_IssueInvoice @ContractID = {0}, @IssuedByEmployeeID = {1}, @InvoiceID = {2} OUTPUT",
                new object[] { contractId, employeeId!, outputParam },
                ct);

            return outputParam.Value is int id ? id : 0;
        }
        catch (SqlException ex)
        {
            logger.LogError(ex, "sp_IssueInvoice failed for contract {ContractID}.", contractId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task ConfirmPaymentAsync(int contractId, int employeeId, CancellationToken ct = default)
    {
        var paymentId = await GetWaitingPaymentIdAsync(contractId, ct);

        try
        {
            await db.Database.ExecuteSqlRawAsync(
                "EXEC dbo.sp_ConfirmPayment @PaymentID = {0}, @EmployeeID = {1}",
                new object[] { paymentId, employeeId },
                ct);
        }
        catch (SqlException ex)
        {
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task RejectPaymentAsync(int contractId, int employeeId, string reason, CancellationToken ct = default)
    {
        var paymentId = await GetWaitingPaymentIdAsync(contractId, ct);

        try
        {
            await db.Database.ExecuteSqlRawAsync(
                "EXEC dbo.sp_RejectPayment @PaymentID = {0}, @EmployeeID = {1}, @Reason = {2}",
                new object[] { paymentId, employeeId, reason.Trim() },
                ct);
        }
        catch (SqlException ex)
        {
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    /// <summary>The submitted payment of a contract, read from the invoice view; the procedure then re-checks it.</summary>
    private async Task<int> GetWaitingPaymentIdAsync(int contractId, CancellationToken ct)
    {
        var invoice = await db.VwInvoiceInfos.AsNoTracking()
            .Where(v => v.ContractId == contractId && v.Status == WorkConstants.InvoiceStatus.Issued)
            .OrderByDescending(v => v.InvoiceId)
            .Select(v => new { v.PaymentId, v.PaymentStatus })
            .FirstOrDefaultAsync(ct);

        if (invoice?.PaymentId is not { } paymentId)
            throw new BusinessException("Error_PaymentNotFound");

        if (invoice.PaymentStatus != WorkConstants.PaymentStatus.Submitted)
            throw new BusinessException("Error_PaymentNotPending");

        return paymentId;
    }

    public async Task RenewAsync(int contractId, DateOnly newEndDate, CancellationToken ct = default)
    {
        try
        {
            await db.Database.ExecuteSqlRawAsync(
                "EXEC dbo.sp_RenewContract @ContractID = {0}, @NewEndDate = {1}",
                new object[] { contractId, newEndDate },
                ct);
        }
        catch (SqlException ex)
        {
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task CancelAsync(int contractId, string? reason, CancellationToken ct = default)
    {
        try
        {
            await db.Database.ExecuteSqlRawAsync(
                "EXEC dbo.sp_CancelContract @ContractID = {0}, @Reason = {1}",
                new object[] { contractId, (string.IsNullOrWhiteSpace(reason) ? null : reason.Trim())! },
                ct);
        }
        catch (SqlException ex)
        {
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task<IReadOnlyList<CustomerOption>> GetCustomersAsync(CancellationToken ct = default) =>
        await db.Customers.AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.CustomerName)
            .Select(c => new CustomerOption(c.CustomerId, c.CustomerName))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Models.ViewModels.EmployeeOption>> GetStaffAsync(CancellationToken ct = default) =>
        await db.Employees.AsNoTracking()
            .OrderBy(e => e.FullName)
            .Select(e => new Models.ViewModels.EmployeeOption(e.EmployeeId, e.FullName))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ProductOption>> GetProductsAsync(CancellationToken ct = default) =>
        await db.ProductServices.AsNoTracking()
            .OrderBy(p => p.ProductName)
            .Select(p => new ProductOption(p.ProductId, p.ProductName, p.ProductType, p.UnitPrice))
            .ToListAsync(ct);
}

public sealed record ContractSearchResult(IReadOnlyList<ContractListRow> Rows, int TotalRows);
