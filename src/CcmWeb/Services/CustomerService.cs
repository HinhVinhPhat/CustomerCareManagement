using CcmWeb.Helpers;
using CcmWeb.Models.EF;
using CcmWeb.Models.Entities;
using CcmWeb.Models.ViewModels;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Globalization;

namespace CcmWeb.Services;

/// <summary>
/// The customer screens. The list is one call to <c>sp_SearchCustomer</c> - filtering, sorting and
/// paging all happen there, and the view's WHERE clause is never rebuilt in C# (AGENTS.md 4). Nothing
/// here deletes a customer: the soft delete goes through <c>sp_SetCustomerStatus</c>.
/// </summary>
public sealed class CustomerService(
    ApplicationDbContext db,
    IStringLocalizer<SharedResource> localizer,
    ILogger<CustomerService> logger) : ICustomerService
{
    public async Task<CustomerSearchResult> SearchAsync(
        CustomerFilter filter, int? ownerEmployeeId, CancellationToken ct = default)
    {
        var keyword = string.IsNullOrWhiteSpace(filter.Q) ? null : filter.Q.Trim();

        List<CustomerSearchRow> rows;

        try
        {
            rows = await db.Database
                .SqlQueryRaw<CustomerSearchRow>(
                    """
                    EXEC dbo.sp_SearchCustomer
                         @Keyword = {0}, @Tier = {1}, @OwnerEmployeeID = {2}, @ActiveOnly = {3},
                         @PageNumber = {4}, @PageSize = {5}, @SortBy = {6}, @SortDesc = {7}
                    """,
                    keyword!,
                    filter.Tier!,
                    ownerEmployeeId!,
                    !filter.IncludeInactive,
                    filter.Page,
                    filter.PageSize,
                    filter.Sort,
                    filter.Desc)
                .ToListAsync(ct);
        }
        catch (SqlException ex)
        {
            logger.LogError(ex, "sp_SearchCustomer failed (page {Page}, size {PageSize}).",
                filter.Page, filter.PageSize);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }

        // The count comes with every row because the procedure counts before it pages; a page past
        // the end has no row at all, and then there is nothing to count.
        var totalRows = rows.Count > 0 ? rows[0].TotalRows : 0;

        var results = rows
            .Select(row => new CustomerListRow(
                row.CustomerId,
                row.CustomerName,
                row.CustomerType,
                row.Email,
                row.Phone,
                row.Address,
                row.Tier,
                row.CreatedDate,
                row.OwnerEmployeeId,
                row.OwnerName,
                row.IsActive,
                row.TotalValue))
            .ToList();

        return new CustomerSearchResult(results, totalRows);
    }

    public async Task<CustomerDetailViewModel?> GetDetailAsync(int customerId, CancellationToken ct = default)
    {
        var found = await db.Customers
            .AsNoTracking()
            .Where(c => c.CustomerId == customerId)
            .Select(c => new { Customer = c, OwnerName = c.OwnerEmployee!.FullName })
            .FirstOrDefaultAsync(ct);

        if (found is null)
        {
            return null;
        }

        // Age and the total contract value are the database's own answers (fn_CustomerAge,
        // fn_CustomerContractTotal), never a calculation in the application.
        var facts = await db.Database
            .SqlQueryRaw<CustomerFacts>(
                "SELECT dbo.fn_CustomerAge({0}) AS Age, dbo.fn_CustomerContractTotal({0}) AS TotalValue",
                customerId)
            .ToListAsync(ct);

        var fact = facts.FirstOrDefault();

        var contracts = await db.VwContractInfos
            .AsNoTracking()
            .Where(v => v.CustomerId == customerId)
            .OrderByDescending(v => v.SignDate)
            .ThenByDescending(v => v.ContractId)
            .ToListAsync(ct);

        var invoices = await db.VwInvoiceInfos
            .AsNoTracking()
            .Where(v => v.CustomerId == customerId)
            .OrderByDescending(v => v.IssuedDate)
            .ThenByDescending(v => v.InvoiceId)
            .ToListAsync(ct);

        var history = await db.VwInteractionHistories
            .AsNoTracking()
            .Where(v => v.CustomerId == customerId)
            .OrderByDescending(v => v.LogTime)
            .ToListAsync(ct);

        var feedback = await db.Feedbacks
            .AsNoTracking()
            .Where(f => f.CustomerId == customerId)
            .OrderByDescending(f => f.CreatedTime)
            .ThenByDescending(f => f.FeedbackId)
            .Select(f => new CustomerFeedbackRow(
                f.FeedbackId,
                f.CreatedTime,
                f.FeedbackType,
                f.Content,
                f.Priority,
                f.FeedbackStatus,
                f.DueDate,
                f.Employee!.FullName))
            .ToListAsync(ct);

        // "Open" is what vw_OpenFeedback says it is (New or InProgress), not a list of statuses here.
        var openFeedback = await db.VwOpenFeedbacks
            .AsNoTracking()
            .CountAsync(v => v.CustomerId == customerId, ct);

        // Average of every answer (care score or survey), so a survey typed by staff counts too.
        var satisfaction = await db.VwSatisfactionScores
            .AsNoTracking()
            .Where(v => v.CustomerId == customerId)
            .Select(v => (double?)v.Csat)
            .AverageAsync(ct);

        // The next plan of this customer: the earliest Planned care task, even beyond seven days.
        // "Overdue/Today/Upcoming" stay the same codes the view already maps; anything later is "Later".
        var planned = await db.Cares
            .AsNoTracking()
            .Where(c => c.CustomerId == customerId
                     && c.Status == WorkConstants.CareStatus.Planned
                     && c.ScheduledDate != null)
            .OrderBy(c => c.ScheduledDate)
            .Select(c => new { c.ScheduledDate })
            .FirstOrDefaultAsync(ct);

        var today = DateOnly.FromDateTime(DateTime.Today);
        var plannedDate = planned?.ScheduledDate;
        var plannedStatus = plannedDate is null ? null
            : plannedDate < today ? WorkConstants.ScheduleStatus.Overdue
            : plannedDate == today ? WorkConstants.ScheduleStatus.Today
            : plannedDate <= today.AddDays(7) ? WorkConstants.ScheduleStatus.Upcoming
            : WorkConstants.ScheduleStatus.Later;

        var customer = found.Customer;

        // The structured part is shown together with the street detail; a legacy row (no codes) is
        // displayed exactly as it was stored, never rebuilt from parts.
        var provinceName = customer.ProvinceCode is { } provinceCode
            ? await db.Provinces.AsNoTracking()
                .Where(p => p.ProvinceCode == provinceCode)
                .Select(p => p.ProvinceName)
                .FirstOrDefaultAsync(ct)
            : null;

        var wardName = customer.WardCode is { } wardCode
            ? await db.Wards.AsNoTracking()
                .Where(w => w.WardCode == wardCode)
                .Select(w => w.WardName)
                .FirstOrDefaultAsync(ct)
            : null;

        return new CustomerDetailViewModel
        {
            Customer = new CustomerHeader(
                customer.CustomerId,
                customer.CustomerName,
                customer.CustomerType,
                customer.Email,
                customer.Phone,
                customer.Gender,
                customer.DateOfBirth,
                ComposeAddress(customer.Address, wardName, provinceName),
                customer.Source,
                customer.CreatedDate,
                customer.Tier,
                customer.OwnerEmployeeId,
                found.OwnerName,
                customer.IsActive,
                fact?.Age,
                fact?.TotalValue ?? 0m),
            Overview = new CustomerOverview
            {
                ContractCount = contracts.Count,
                TotalValue = fact?.TotalValue ?? 0m,
                AverageSatisfaction = satisfaction,
                OpenFeedbackCount = openFeedback,
                NextAppointmentDate = plannedDate,
                NextAppointmentStatus = plannedStatus
            },
            Contracts = contracts
                .Select(c => new CustomerContractRow(
                    c.ContractId, c.SignDate, c.EndDate, c.DaysRemaining, c.TotalValue, c.Status, c.Note, c.FullName))
                .ToList(),
            Invoices = invoices
                .Select(i => new CustomerInvoiceRow(
                    i.InvoiceId, i.InvoiceNo, i.ContractId, i.IssuedDate, i.DueDate, i.TotalAmount, i.Status, i.PaymentStatus))
                .ToList(),
            History = history
                .Select(h => new CustomerHistoryRow(
                    h.LogTime, h.Category, h.SubType, h.Content, h.Result, h.FullName))
                .ToList(),
            Feedback = feedback
        };
    }

    public async Task<CustomerFormViewModel?> GetForEditAsync(int customerId, CancellationToken ct = default)
    {
        var customer = await db.Customers
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.CustomerId == customerId, ct);

        if (customer is null)
        {
            return null;
        }

        return new CustomerFormViewModel
        {
            CustomerId = customer.CustomerId,
            CustomerName = customer.CustomerName,
            CustomerType = customer.CustomerType,
            Email = customer.Email,
            Phone = customer.Phone,
            Gender = customer.Gender,
            DateOfBirth = customer.DateOfBirth,
            Address = customer.Address,
            ProvinceCode = customer.ProvinceCode,
            WardCode = customer.WardCode,
            Source = customer.Source,
            OwnerEmployeeId = customer.OwnerEmployeeId,
            Owners = await GetOwnersAsync(ct),
            Provinces = await GetProvincesAsync(ct),
            Wards = customer.ProvinceCode is { } provinceCode
                ? await GetWardsAsync(provinceCode, ct)
                : []
        };
    }

    public async Task<int> CreateAsync(CustomerFormViewModel form, CancellationToken ct = default)
    {
        await EnsureAddressAsync(form, ct);

        // Tier, CreatedDate and IsActive are left to the database defaults and to the trigger that
        // owns the tier, so the application never invents them.
        var customer = new Customer();
        Apply(form, customer);

        db.Customers.Add(customer);
        await SaveAsync(ct);

        return customer.CustomerId;
    }

    public async Task UpdateAsync(int customerId, CustomerFormViewModel form, CancellationToken ct = default)
    {
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.CustomerId == customerId, ct)
            ?? throw new BusinessException("Error_CustomerNotFound");

        await EnsureAddressAsync(form, ct);
        Apply(form, customer);
        await SaveAsync(ct);
    }

    public async Task SetStatusAsync(int customerId, bool isActive, CancellationToken ct = default)
    {
        try
        {
            await db.Database.ExecuteSqlRawAsync(
                "EXEC dbo.sp_SetCustomerStatus @CustomerID = {0}, @IsActive = {1}",
                [customerId, isActive],
                ct);
        }
        catch (SqlException ex)
        {
            // 50006 when the customer is not there (the procedure checks before it updates).
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task<int> BulkAsync(
        string action, IReadOnlyList<int> ids, int? ownerId, CancellationToken ct = default)
    {
        if (!WorkConstants.Customers.BulkActions.All.Contains(action))
        {
            throw new BusinessException("Error_Unexpected");
        }

        var selected = (ids ?? [])
            .Where(id => id > 0)
            .Distinct()
            .Take(WorkConstants.Customers.BulkMax)
            .ToList();

        if (selected.Count == 0)
        {
            throw new BusinessException("Customer_BulkNothing");
        }

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);

            var customers = await db.Customers
                .Where(customer => selected.Contains(customer.CustomerId))
                .ToListAsync(ct);

            if (customers.Count == 0)
            {
                throw new BusinessException("Error_CustomerNotFound");
            }

            if (action == WorkConstants.Customers.BulkActions.Assign)
            {
                if (ownerId is null
                    || !await db.Employees.AnyAsync(employee => employee.EmployeeId == ownerId, ct))
                {
                    throw new BusinessException("Validation_CustomerOwnerInvalid");
                }

                // OwnerEmployeeID is not owned by a trigger, so EF may write it directly; Tier and
                // TotalValue are never touched (AGENTS.md 4).
                foreach (var customer in customers)
                {
                    customer.OwnerEmployeeId = ownerId;
                }

                await SaveAsync(ct);
            }
            else
            {
                var isActive = action == WorkConstants.Customers.BulkActions.Activate;

                foreach (var customer in customers)
                {
                    await db.Database.ExecuteSqlRawAsync(
                        "EXEC dbo.sp_SetCustomerStatus @CustomerID = {0}, @IsActive = {1}",
                        [customer.CustomerId, isActive],
                        ct);
                }
            }

            await transaction.CommitAsync(ct);

            return customers.Count;
        }
        catch (BusinessException)
        {
            throw;
        }
        catch (Exception ex) when (ex is SqlException or DbUpdateException)
        {
            logger.LogWarning(ex, "A bulk customer action failed.");
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task<CustomerImportResult> ImportAsync(
        IReadOnlyList<CustomerImportRow> rows, int? defaultOwnerId, CancellationToken ct = default)
    {
        if (rows.Count > WorkConstants.Customers.ImportMaxRows)
        {
            throw new BusinessException("Validation_ImportTooManyRows");
        }

        var owners = await GetOwnersAsync(ct);
        var ownerByName = await db.Accounts
            .AsNoTracking()
            .Select(account => new { account.Username, account.EmployeeId })
            .ToListAsync(ct);

        var accounts = ownerByName
            .GroupBy(account => account.Username, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First().EmployeeId, StringComparer.OrdinalIgnoreCase);

        var knownEmails = await db.Customers
            .AsNoTracking()
            .Where(customer => customer.Email != null)
            .Select(customer => customer.Email!)
            .ToListAsync(ct);

        var emails = new HashSet<string>(knownEmails, StringComparer.OrdinalIgnoreCase);
        var errors = new List<CustomerImportError>();
        var added = new List<Customer>();

        foreach (var row in rows)
        {
            var errorKey = BuildImportForm(row, defaultOwnerId, owners, accounts, out var form);

            if (errorKey is not null)
            {
                errors.Add(new CustomerImportError(row.LineNumber, row.CustomerName, errorKey));
                continue;
            }

            if (form!.Email is not null && emails.Contains(form.Email))
            {
                errors.Add(new CustomerImportError(row.LineNumber, row.CustomerName, "Error_ImportDuplicateEmail"));
                continue;
            }

            var customer = new Customer();
            Apply(form, customer);
            added.Add(customer);

            if (form.Email is not null)
            {
                emails.Add(form.Email);
            }
        }

        if (added.Count > 0)
        {
            db.Customers.AddRange(added);
            await SaveAsync(ct);
        }

        return new CustomerImportResult { Imported = added.Count, Errors = errors };
    }

    /// <summary>
    /// Turns one CSV row into the same form the add screen posts and validates it there, so the rules
    /// cannot drift. Null means the row is good; otherwise the resource key of the first problem.
    /// </summary>
    private string? BuildImportForm(
        CustomerImportRow row,
        int? defaultOwnerId,
        IReadOnlyList<EmployeeOption> owners,
        IReadOnlyDictionary<string, int> accounts,
        out CustomerFormViewModel? form)
    {
        form = null;

        var type = MapCode(row.CustomerType, WorkConstants.CustomerTypes.All,
            ("Cá nhân", WorkConstants.CustomerTypes.Individual),
            ("Doanh nghiệp", WorkConstants.CustomerTypes.Business));

        if (row.CustomerType is not null && type is null)
        {
            return "Validation_CustomerTypeInvalid";
        }

        var gender = MapCode(row.Gender, WorkConstants.CustomerGenders.All,
            ("Nam", WorkConstants.CustomerGenders.Male),
            ("Nữ", WorkConstants.CustomerGenders.Female),
            ("Khác", WorkConstants.CustomerGenders.Other));

        if (row.Gender is not null && gender is null)
        {
            return "Validation_CustomerGenderInvalid";
        }

        DateOnly? dateOfBirth = null;

        if (row.DateOfBirth is not null)
        {
            if (!TryParseDate(row.DateOfBirth, out var parsed))
            {
                return "Error_ImportDateInvalid";
            }

            dateOfBirth = parsed;
        }

        int? ownerId = defaultOwnerId;

        if (!string.IsNullOrWhiteSpace(row.OwnerUsername))
        {
            if (!accounts.TryGetValue(row.OwnerUsername.Trim(), out var employeeId))
            {
                return "Error_ImportOwnerUnknown";
            }

            ownerId = employeeId;
        }

        form = new CustomerFormViewModel
        {
            CustomerName = row.CustomerName,
            CustomerType = type ?? WorkConstants.CustomerTypes.Individual,
            Email = row.Email,
            Phone = row.Phone,
            Gender = gender,
            DateOfBirth = dateOfBirth,
            Address = row.Address,
            Source = row.Source,
            OwnerEmployeeId = ownerId,
            Owners = owners
        };

        var results = new List<ValidationResult>();
        if (!Validator.TryValidateObject(form, new ValidationContext(form), results, validateAllProperties: true))
        {
            return results.FirstOrDefault()?.ErrorMessage ?? "Error_Unexpected";
        }

        return null;
    }

    private static string? MapCode(string? value, string[] codes, params (string Label, string Code)[] aliases)
    {
        if (value is null)
        {
            return null;
        }

        var text = value.Trim();

        if (codes.Contains(text, StringComparer.OrdinalIgnoreCase))
        {
            return codes.First(code => string.Equals(code, text, StringComparison.OrdinalIgnoreCase));
        }

        foreach (var (label, code) in aliases)
        {
            if (string.Equals(label, text, StringComparison.OrdinalIgnoreCase))
            {
                return code;
            }
        }

        return null;
    }

    private static bool TryParseDate(string value, out DateOnly date)
    {
        var formats = new[] { "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd" };

        return DateOnly.TryParseExact(
            value.Trim(), formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }

    public async Task<IReadOnlyList<EmployeeOption>> GetOwnersAsync(CancellationToken ct = default) =>
        await db.Employees
            .AsNoTracking()
            .OrderBy(e => e.FullName)
            .Select(e => new EmployeeOption(e.EmployeeId, e.FullName))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<AddressOption>> GetProvincesAsync(CancellationToken ct = default) =>
        await db.Provinces
            .AsNoTracking()
            .OrderBy(p => p.ProvinceName)
            .Select(p => new AddressOption(p.ProvinceCode, p.ProvinceName))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<AddressOption>> GetWardsAsync(
        int provinceCode, CancellationToken ct = default) =>
        await db.Wards
            .AsNoTracking()
            // Inactive rows are kept for old addresses and still need to appear on the edit form.
            .Where(w => w.ProvinceCode == provinceCode)
            .OrderBy(w => w.WardName)
            .Select(w => new AddressOption(w.WardCode, w.WardName))
            .ToListAsync(ct);

    public async Task PopulateAddressAsync(CustomerFormViewModel form, CancellationToken ct = default)
    {
        form.Provinces = await GetProvincesAsync(ct);
        form.Wards = form.ProvinceCode is { } provinceCode
            ? await GetWardsAsync(provinceCode, ct)
            : [];
    }

    public async Task<IReadOnlyList<CustomerSuggestion>> SuggestAsync(
        string? keyword, int count, CancellationToken ct = default)
    {
        var term = keyword?.Trim();

        // Gõ một ký tự thì chưa gọi cơ sở dữ liệu: vừa nhanh, vừa tránh một loạt truy vấn vô ích.
        if (term is null || term.Length < WorkConstants.Search.MinKeywordLength)
        {
            return [];
        }

        var size = Math.Clamp(count, 1, WorkConstants.Search.SuggestionCount);

        try
        {
            var rows = await db.Database
                .SqlQueryRaw<CustomerSearchRow>(
                    """
                    EXEC dbo.sp_SearchCustomer
                         @Keyword = {0}, @ActiveOnly = {1}, @PageNumber = {2}, @PageSize = {3},
                         @SortBy = {4}
                    """,
                    term,
                    true,
                    1,
                    size,
                    CustomerFilter.SortByName)
                .ToListAsync(ct);

            return rows
                .Select(row => new CustomerSuggestion(
                    row.CustomerId,
                    row.CustomerName,
                    row.CustomerType,
                    localizer.Label("CustomerType", row.CustomerType).Value))
                .ToList();
        }
        catch (SqlException ex)
        {
            logger.LogError(ex, "sp_SearchCustomer failed for the quick search.");
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    /// <summary>
    /// Checks the posted province/ward pair against the catalogue. The dropdowns already limit the
    /// choice, but a hand-crafted POST must not be able to store a ward of another province.
    /// </summary>
    private async Task EnsureAddressAsync(CustomerFormViewModel form, CancellationToken ct)
    {
        if (form.ProvinceCode is null && form.WardCode is null)
        {
            return;
        }

        if (form.ProvinceCode is not { } provinceCode)
        {
            throw new BusinessException("Validation_CustomerWardRequiresProvince");
        }

        if (!await db.Provinces.AnyAsync(p => p.ProvinceCode == provinceCode, ct))
        {
            throw new BusinessException("Error_CustomerProvinceInvalid");
        }

        if (form.WardCode is { } wardCode
            && !await db.Wards.AnyAsync(
                w => w.WardCode == wardCode && w.ProvinceCode == provinceCode, ct))
        {
            throw new BusinessException("Error_CustomerWardInvalid");
        }
    }

    /// <summary>
    /// Copies the form onto the entity. An empty optional field becomes NULL, never an empty string,
    /// and a business customer always loses its gender and date of birth, so CHK_Customer_Business
    /// can never be violated by a hand-crafted POST.
    /// </summary>
    private static void Apply(CustomerFormViewModel form, Customer customer)
    {
        var isBusiness = WorkConstants.CustomerTypes.IsBusiness(form.CustomerType);

        customer.CustomerName = form.CustomerName.Trim();
        customer.CustomerType = form.CustomerType;
        customer.Email = Trimmed(form.Email);
        customer.Phone = Trimmed(form.Phone);
        customer.Gender = isBusiness ? null : Trimmed(form.Gender);
        customer.DateOfBirth = isBusiness ? null : form.DateOfBirth;
        customer.Address = Trimmed(form.Address);
        customer.ProvinceCode = form.ProvinceCode;
        customer.WardCode = form.WardCode;
        customer.Source = Trimmed(form.Source);
        customer.OwnerEmployeeId = form.OwnerEmployeeId;
    }

    /// <summary>
    /// The address as one line: street detail first, then ward, then province. With no structured
    /// parts it returns the stored text untouched, which is what keeps old three-level addresses
    /// readable.
    /// </summary>
    private static string? ComposeAddress(string? street, string? wardName, string? provinceName)
    {
        var parts = new[] { street, wardName, provinceName }
            .Where(part => !string.IsNullOrWhiteSpace(part))
            .Select(part => part!.Trim());

        var joined = string.Join(", ", parts);

        return string.IsNullOrWhiteSpace(joined) ? null : joined;
    }

    private static string? Trimmed(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private async Task SaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            // CHK_Customer_*, FK_Customer_Owner and UX_Customer_Email (2601) all arrive here. A
            // resource key travels up; the English text SQL Server produced never reaches a screen.
            logger.LogWarning(ex, "Saving a customer failed.");
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }
}

/// <summary>
/// One row of <c>sp_SearchCustomer</c>, including the count of matches before paging. A plain class
/// with settable properties is what the raw query can materialise.
/// </summary>
public sealed class CustomerSearchRow
{
    public int CustomerId { get; set; }

    public string CustomerName { get; set; } = null!;

    public string CustomerType { get; set; } = null!;

    public string? Email { get; set; }

    public string? Phone { get; set; }

    public string? Address { get; set; }

    public string Tier { get; set; } = null!;

    public DateOnly CreatedDate { get; set; }

    public int? OwnerEmployeeId { get; set; }

    public string? OwnerName { get; set; }

    public bool IsActive { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalValue { get; set; }

    /// <summary>Matching customers in total, counted by the procedure before it pages.</summary>
    public int TotalRows { get; set; }
}

/// <summary>The two values the detail header takes from scalar functions.</summary>
public sealed class CustomerFacts
{
    /// <summary>Null for a business customer, which has no date of birth.</summary>
    public int? Age { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalValue { get; set; }
}
