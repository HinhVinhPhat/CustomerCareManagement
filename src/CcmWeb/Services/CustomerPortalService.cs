using CcmWeb.Helpers;
using CcmWeb.Models.EF;
using CcmWeb.Models.Entities;
using CcmWeb.Models.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace CcmWeb.Services;

/// <summary>
/// The customer portal (M09): a <c>CUSTOMER_ACCOUNT</c> signs in with its own cookie role and sees
/// only its own contracts and service requests. The employee <c>ACCOUNT</c> table is never touched.
/// </summary>
public sealed class CustomerPortalService(
    ApplicationDbContext db,
    IContractService contracts,
    IPasswordHasher<CustomerAccount> passwordHasher,
    IStringLocalizer<SharedResource> localizer,
    ILogger<CustomerPortalService> logger) : ICustomerPortalService
{
    // Only used as the user argument of PasswordHasher, which ignores it.
    private static readonly CustomerAccount HashingProbe = new();

    public async Task<CustomerLoginOutcome> AuthenticateAsync(string username, string password)
    {
        var account = await db.CustomerAccounts
            .Include(a => a.Customer)
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Username == username);

        if (account is null)
        {
            // Hash anyway so the response time does not reveal whether the username exists.
            passwordHasher.HashPassword(HashingProbe, password);
            return new CustomerLoginOutcome(CustomerLoginResult.InvalidCredentials, null);
        }

        var (verified, needsRehash) = VerifyPassword(account, password);
        if (!verified)
        {
            logger.LogInformation("Failed portal sign-in attempt for {Username}", username);
            return new CustomerLoginOutcome(CustomerLoginResult.InvalidCredentials, null);
        }

        // Reported only after the password matched, so nobody can probe account states.
        if (!account.IsActive)
        {
            return new CustomerLoginOutcome(CustomerLoginResult.Locked, null);
        }

        if (!account.IsApproved)
        {
            return new CustomerLoginOutcome(CustomerLoginResult.NotApproved, null);
        }

        var storedHash = needsRehash ? passwordHasher.HashPassword(HashingProbe, password) : account.PasswordHash;

        await db.CustomerAccounts
            .Where(a => a.CustomerAccountId == account.CustomerAccountId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(a => a.PasswordHash, storedHash)
                .SetProperty(a => a.LastLoginTime, DateTime.Now));

        return new CustomerLoginOutcome(
            CustomerLoginResult.Success,
            new AuthenticatedCustomer(
                account.CustomerAccountId,
                account.CustomerId,
                account.Username,
                account.Customer.CustomerName));
    }

    public async Task<PortalOverview> GetOverviewAsync(int customerId, CancellationToken ct = default)
    {
        // The same status pairs the dashboard uses: "effective" contracts count as revenue, and an
        // item is still open while it is New or InProgress.
        var activeContracts = await db.VwContractInfos.AsNoTracking()
            .CountAsync(v => v.CustomerId == customerId && v.Status == WorkConstants.ContractStatus.Active, ct);

        var effectiveStatuses = WorkConstants.ContractStatus.Effective;
        var effectiveValue = await db.VwContractInfos.AsNoTracking()
            .Where(v => v.CustomerId == customerId && effectiveStatuses.Contains(v.Status))
            .SumAsync(v => (decimal?)v.TotalValue, ct) ?? 0m;

        var openRequestStatuses = new[]
        {
            WorkConstants.ServiceRequestStatus.New, WorkConstants.ServiceRequestStatus.InProgress
        };
        var openRequests = await db.VwServiceRequestInfos.AsNoTracking()
            .CountAsync(v => v.CustomerId == customerId && openRequestStatuses.Contains(v.Status), ct);

        var openFeedbackStatuses = new[]
        {
            WorkConstants.FeedbackStatuses.New, WorkConstants.FeedbackStatuses.InProgress
        };
        var openFeedbacks = await db.Feedbacks.AsNoTracking()
            .CountAsync(f => f.CustomerId == customerId && openFeedbackStatuses.Contains(f.FeedbackStatus), ct);

        // M10: hợp đồng đã gửi chờ khách quyết định, và hợp đồng khách đã đồng ý mà hóa đơn còn mở.
        var pendingConfirmation = await db.VwContractInfos.AsNoTracking()
            .CountAsync(v => v.CustomerId == customerId && v.Status == WorkConstants.ContractStatus.Sent, ct);

        var openInvoiceContracts = db.VwInvoiceInfos
            .AsNoTracking()
            .Where(v => v.CustomerId == customerId && v.Status == WorkConstants.InvoiceStatus.Issued)
            .Select(v => v.ContractId);

        var awaitingPayment = await db.VwContractInfos.AsNoTracking()
            .CountAsync(
                v => v.CustomerId == customerId
                  && v.Status == WorkConstants.ContractStatus.AwaitingPayment
                  && openInvoiceContracts.Contains(v.ContractId), ct);

        return new PortalOverview(
            activeContracts, effectiveValue, openRequests, openFeedbacks,
            pendingConfirmation, awaitingPayment);
    }

    public async Task<IReadOnlyList<PortalTodoItem>> GetTodoAsync(
        int customerId, CancellationToken ct = default)
    {
        var items = new List<PortalTodoItem>();

        var pending = await db.VwContractInfos.AsNoTracking()
            .Where(v => v.CustomerId == customerId && v.Status == WorkConstants.ContractStatus.Sent)
            .OrderBy(v => v.SentDate)
            .ThenBy(v => v.ContractId)
            .Take(WorkConstants.Portal.TodoItemCount)
            .Select(v => v.ContractId)
            .ToListAsync(ct);

        items.AddRange(pending.Select(contractId => new PortalTodoItem(
            localizer["Portal_Bell_Item_Contract", contractId],
            localizer["Portal_Bell_Detail_Pending"],
            $"/portal/contracts/{contractId}")));

        var dueLimit = DateOnly.FromDateTime(DateTime.Today).AddDays(WorkConstants.Bell.PortalInvoiceDueDays);
        var invoices = await db.VwInvoiceInfos.AsNoTracking()
            .Where(v => v.CustomerId == customerId
                     && v.Status == WorkConstants.InvoiceStatus.Issued
                     && v.DueDate <= dueLimit)
            .OrderBy(v => v.DueDate)
            .Take(WorkConstants.Portal.TodoItemCount)
            .Select(v => new { v.InvoiceNo, v.ContractId, v.DueDate })
            .ToListAsync(ct);

        items.AddRange(invoices.Select(invoice => new PortalTodoItem(
            invoice.InvoiceNo,
            localizer["Portal_Bell_Detail_Due", Utils.FormatDate(invoice.DueDate)],
            $"/portal/contracts/{invoice.ContractId}")));

        return items.Take(WorkConstants.Portal.TodoItemCount).ToList();
    }

    public async Task<IReadOnlyList<PortalContractRow>> GetContractsAsync(
        int customerId, CancellationToken ct = default) =>
        await db.VwContractInfos.AsNoTracking()
            .Where(v => v.CustomerId == customerId)
            .OrderByDescending(v => v.SignDate)
            .ThenByDescending(v => v.ContractId)
            .Select(v => new PortalContractRow(
                v.ContractId, v.SignDate, v.EndDate, v.TotalValue, v.Status))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<PortalRequestRow>> GetRequestsAsync(
        int customerId, CancellationToken ct = default) =>
        await db.VwServiceRequestInfos.AsNoTracking()
            .Where(v => v.CustomerId == customerId)
            .OrderByDescending(v => v.CreatedTime)
            .Select(v => new PortalRequestRow(
                v.RequestId, v.TypeName, v.Title, v.Priority, v.Status, v.CreatedTime))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<PortalFeedbackRow>> GetFeedbacksAsync(
        int customerId, CancellationToken ct = default) =>
        await db.Feedbacks.AsNoTracking()
            .Where(f => f.CustomerId == customerId)
            .OrderByDescending(f => f.CreatedTime)
            .ThenByDescending(f => f.FeedbackId)
            .Select(f => new PortalFeedbackRow(
                f.FeedbackId, f.FeedbackType, f.Content, f.Priority, f.FeedbackStatus, f.CreatedTime))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<PortalCareRow>> GetCaresAsync(
        int customerId, CancellationToken ct = default) =>
        await db.Cares.AsNoTracking()
            // Only completed work is history; a Planned row has no date and no performing employee.
            .Where(c => c.CustomerId == customerId && c.Status == WorkConstants.CareStatus.Done)
            .OrderByDescending(c => c.CareDate)
            .ThenByDescending(c => c.CareId)
            // Content and Result are internal notes; the customer only sees who, when and what is next.
            .Select(c => new PortalCareRow(
                c.CareId, c.CareDate, c.CareType, c.Employee!.FullName, c.NextAppointmentDate))
            .ToListAsync(ct);

    public async Task<PortalProfile?> GetProfileAsync(int customerId, CancellationToken ct = default)
    {
        var account = await db.CustomerAccounts.AsNoTracking()
            .Include(a => a.Customer).ThenInclude(c => c.ProvinceCodeNavigation)
            .Include(a => a.Customer).ThenInclude(c => c.WardCodeNavigation)
            .FirstOrDefaultAsync(a => a.CustomerId == customerId, ct);

        if (account is null)
        {
            return null;
        }

        var customer = account.Customer;

        return new PortalProfile(
            customer.CustomerName,
            customer.CustomerType,
            customer.Tier,
            customer.Email,
            customer.Phone,
            customer.Address,
            customer.WardCodeNavigation?.WardName,
            customer.ProvinceCodeNavigation?.ProvinceName,
            customer.CreatedDate,
            customer.IsActive,
            account.Username,
            account.LastLoginTime);
    }

    /// <summary>Accepts the demo SHA2 hash as well as the PasswordHasher hash, like the staff sign-in.</summary>
    private (bool Verified, bool NeedsRehash) VerifyPassword(CustomerAccount account, string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return (false, false);
        }

        if (Utils.IsLegacySha256Hash(account.PasswordHash))
        {
            return (Utils.VerifyLegacySha256(password, account.PasswordHash), true);
        }

        return passwordHasher.VerifyHashedPassword(account, account.PasswordHash, password)
            switch
            {
                PasswordVerificationResult.Success => (true, false),
                PasswordVerificationResult.SuccessRehashNeeded => (true, true),
                _ => (false, false)
            };
    }

    public async Task<ContractDetailViewModel?> GetContractDetailAsync(
        int customerId, int contractId, CancellationToken ct = default)
    {
        // The staff page already builds this from vw_ContractInfo/vw_ContractDetail; the portal only
        // adds the ownership check, so both screens show the same numbers.
        var detail = await contracts.GetDetailAsync(contractId, ct);
        return detail is null || detail.Header.CustomerId != customerId ? null : detail;
    }

    public async Task RespondAsync(
        int customerId, int contractId, bool accept, string? reason, CancellationToken ct = default)
    {
        try
        {
            await db.Database.ExecuteSqlRawAsync(
                "EXEC dbo.sp_RespondContract @ContractID = {0}, @CustomerID = {1}, @Accept = {2}, @Reason = {3}",
                [contractId, customerId, accept, reason?.Trim()!],
                ct);
        }
        catch (SqlException ex)
        {
            logger.LogWarning(ex, "sp_RespondContract failed for contract {ContractID}.", contractId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task SubmitPaymentAsync(
        int customerId, int contractId, string proofFilePath, string proofFileName,
        CancellationToken ct = default)
    {
        // The amount is the invoice total, never something the browser sends; the procedure re-checks
        // it together with the ownership and the contract state.
        var invoice = await db.VwInvoiceInfos.AsNoTracking()
            .Where(v => v.ContractId == contractId
                        && v.CustomerId == customerId
                        && v.Status == WorkConstants.InvoiceStatus.Issued)
            .OrderByDescending(v => v.InvoiceId)
            .Select(v => new { v.InvoiceId, v.TotalAmount })
            .FirstOrDefaultAsync(ct)
            ?? throw new BusinessException("Error_InvoiceNotFound");

        try
        {
            var outputParam = new SqlParameter("@PaymentID", System.Data.SqlDbType.Int)
            {
                Direction = System.Data.ParameterDirection.Output,
            };

            await db.Database.ExecuteSqlRawAsync(
                "EXEC dbo.sp_SubmitPayment @InvoiceID = {0}, @CustomerID = {1}, @Amount = {2}, " +
                "@Method = {3}, @ProofFilePath = {4}, @ProofFileName = {5}, @PaymentID = {6} OUTPUT",
                [invoice.InvoiceId, customerId, invoice.TotalAmount,
                    WorkConstants.PaymentMethods.BankTransfer, proofFilePath, proofFileName, outputParam],
                ct);
        }
        catch (SqlException ex)
        {
            logger.LogWarning(ex, "sp_SubmitPayment failed for contract {ContractID}.", contractId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task<IReadOnlyList<ServiceTypeOption>> GetServiceTypesAsync(CancellationToken ct = default) =>
        await db.ServiceTypes.AsNoTracking()
            .Where(t => t.IsActive)
            .OrderBy(t => t.SortOrder)
            .ThenBy(t => t.TypeName)
            .Select(t => new ServiceTypeOption(t.ServiceTypeId, t.TypeName))
            .ToListAsync(ct);

    public async Task CreateRequestAsync(
        int customerId, PortalRequestFormViewModel form, CancellationToken ct = default)
    {
        if (form.ServiceTypeId is not { } serviceTypeId
            || !await db.ServiceTypes.AsNoTracking().AnyAsync(t => t.ServiceTypeId == serviceTypeId && t.IsActive, ct))
        {
            throw new BusinessException("Validation_PortalServiceTypeRequired");
        }

        if (form.ContractId is { } contractId
            && !await db.Contracts.AsNoTracking()
                .AnyAsync(c => c.ContractId == contractId && c.CustomerId == customerId, ct))
        {
            throw new BusinessException("Validation_PortalContractInvalid");
        }

        if (!WorkConstants.FeedbackPriorities.All.Contains(form.Priority))
        {
            throw new BusinessException("Validation_FeedbackPriorityInvalid");
        }

        var request = new ServiceRequest
        {
            CustomerId = customerId,
            ServiceTypeId = serviceTypeId,
            ContractId = form.ContractId,
            Title = form.Title.Trim(),
            Content = string.IsNullOrWhiteSpace(form.Content) ? null : form.Content.Trim(),
            Priority = form.Priority,
            Status = WorkConstants.ServiceRequestStatus.New,
            CreatedTime = DateTime.Now,
        };

        db.ServiceRequests.Add(request);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "Sending a service request failed for customer {CustomerID}.", customerId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task CancelRequestAsync(int customerId, int requestId, CancellationToken ct = default)
    {
        var request = await db.ServiceRequests
            .FirstOrDefaultAsync(r => r.RequestId == requestId && r.CustomerId == customerId, ct)
            ?? throw new BusinessException("Error_PortalRequestNotFound");

        if (request.Status != WorkConstants.ServiceRequestStatus.New)
        {
            throw new BusinessException("Error_PortalRequestState");
        }

        request.Status = WorkConstants.ServiceRequestStatus.Cancelled;
        request.CompletedDate = DateOnly.FromDateTime(DateTime.Today);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "Cancelling request {RequestID} failed.", requestId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task<PortalRequestDetail?> GetRequestAsync(
        int customerId, int requestId, CancellationToken ct = default) =>
        await db.VwServiceRequestInfos.AsNoTracking()
            .Where(v => v.RequestId == requestId && v.CustomerId == customerId)
            .Select(v => new PortalRequestDetail(
                v.RequestId, v.ContractId, v.TypeName, v.Title, v.Content, v.Priority,
                v.Status, v.CreatedTime, v.Response, v.CompletedDate))
            .FirstOrDefaultAsync(ct);

    public async Task CreateFeedbackAsync(
        int customerId, PortalFeedbackFormViewModel form, CancellationToken ct = default)
    {
        if (form.FeedbackType is null || !WorkConstants.FeedbackTypes.All.Contains(form.FeedbackType))
        {
            throw new BusinessException("Validation_PortalFeedbackTypeInvalid");
        }

        if (string.IsNullOrWhiteSpace(form.Content))
        {
            throw new BusinessException("Validation_PortalFeedbackContentRequired");
        }

        if (!WorkConstants.FeedbackPriorities.All.Contains(form.Priority))
        {
            throw new BusinessException("Validation_FeedbackPriorityInvalid");
        }

        if (form.ServiceRequestId is { } requestId
            && !await db.ServiceRequests.AsNoTracking()
                .AnyAsync(r => r.RequestId == requestId && r.CustomerId == customerId, ct))
        {
            throw new BusinessException("Error_PortalFeedbackLinkInvalid");
        }

        var feedback = new Feedback
        {
            CustomerId = customerId,
            // A customer's feedback starts unassigned; only vw_OpenFeedback defines what may follow.
            EmployeeId = null,
            ServiceRequestId = form.ServiceRequestId,
            CreatedTime = DateTime.Now,
            FeedbackType = form.FeedbackType,
            Content = form.Content.Trim(),
            Priority = form.Priority,
            FeedbackStatus = WorkConstants.FeedbackStatuses.New,
            Note = null,
        };

        db.Feedbacks.Add(feedback);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "Sending feedback failed for customer {CustomerID}.", customerId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task ChangePasswordAsync(
        int customerAccountId, ChangePasswordViewModel form, CancellationToken ct = default)
    {
        var account = await db.CustomerAccounts
            .FirstOrDefaultAsync(a => a.CustomerAccountId == customerAccountId, ct)
            ?? throw new BusinessException("Error_AccountNotFound");

        var (verified, needsRehash) = VerifyPassword(account, form.CurrentPassword);
        if (!verified)
        {
            throw new BusinessException("Error_CurrentPasswordWrong");
        }

        if (!PasswordRules.IsAcceptable(form.NewPassword))
        {
            throw new BusinessException("Error_PasswordTooShort");
        }

        if (!needsRehash && form.NewPassword == form.CurrentPassword)
        {
            throw new BusinessException("Error_PasswordSameAsOld");
        }

        account.PasswordHash = passwordHasher.HashPassword(account, form.NewPassword);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "Changing the password of customer account {AccountID} failed.", customerAccountId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }
}
