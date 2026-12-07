using CcmWeb.Helpers;
using CcmWeb.Models.EF;
using CcmWeb.Models.Entities;
using CcmWeb.Models.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace CcmWeb.Services;

/// <summary>
/// The care schedule, the open tasks and the care log. Every write goes through a procedure of file
/// 07, so the lifecycle (only a Planned task can be completed, moved or cancelled), the schedule
/// date rule and the next task planned in the same transaction all stay in the database.
/// </summary>
public sealed class CareService(ApplicationDbContext db, ILogger<CareService> logger) : ICareService
{
    /// <summary>Result set of <c>sp_AddCareTask</c>.</summary>
    private sealed record NewCareRow(int CareId);

    /// <summary>Result set of <c>sp_CompleteCare</c>.</summary>
    private sealed record NextCareRow(int? NextCareId);

    public async Task<IReadOnlyList<CareScheduleRow>> GetScheduleAsync(CancellationToken ct = default)
    {
        var rows = await db.VwCareSchedules
            .AsNoTracking()
            .OrderBy(v => v.NextAppointmentDate)
            .ThenBy(v => v.CustomerName)
            .Select(v => new CareScheduleRow(
                v.CareId,
                v.CustomerId,
                v.CustomerName,
                v.Phone,
                v.EmployeeId,
                v.FullName,
                v.CareType,
                v.Content,
                v.NextAppointmentDate,
                v.ScheduleStatus))
            .ToListAsync(ct);

        return rows;
    }

    public async Task<CareMyTasksViewModel> GetMyTasksAsync(
        int? employeeId, string? role, bool showAll, CancellationToken ct = default)
    {
        var query = db.VwMyCareTasks.AsNoTracking();

        // "My tasks" means mine; a Manager may switch to the whole team.
        var all = showAll && role == WorkConstants.Roles.Manager;

        if (!all)
        {
            query = employeeId is null
                ? query.Where(v => false)
                : query.Where(v => v.AssignedEmployeeId == employeeId);
        }

        var rows = await query
            .OrderBy(v => v.ScheduledDate)
            .ThenBy(v => v.CustomerName)
            .Select(v => new CareTaskRow(
                v.CareId,
                v.CustomerId,
                v.CustomerName,
                v.Phone,
                v.Tier,
                v.AssignedEmployeeId,
                v.AssignedName,
                v.CareType,
                v.Content,
                v.ScheduledDate,
                v.DaysUntilDue,
                v.ScheduleStatus,
                v.ContractId,
                v.FeedbackId,
                v.ContactPersonId,
                v.ContactPersonName,
                v.RuleId,
                v.RuleName))
            .ToListAsync(ct);

        return new CareMyTasksViewModel { Rows = rows, ShowAll = all };
    }

    public async Task<CareSearchResult> SearchLogAsync(
        CareFilter filter, CancellationToken ct = default)
    {
        // A Planned row has no CareDate and no performing employee; it is not history yet. The log is
        // Done only unless the reader asks for another status - the global search links here with
        // status=All so a task found there can be opened from the list too (M16).
        var query = db.Cares.AsNoTracking();

        if (filter.Status is null)
        {
            query = query.Where(c => c.Status == WorkConstants.CareStatus.Done);
        }
        else if (filter.Status != WorkConstants.CareStatus.FilterAll)
        {
            query = query.Where(c => c.Status == filter.Status);
        }

        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            var q = filter.Q.Trim();
            query = query.Where(c => c.Customer.CustomerName.Contains(q)
                                  || (c.Content != null && c.Content.Contains(q)));
        }

        if (filter.Staff is { } staff)
        {
            query = query.Where(c => c.EmployeeId == staff);
        }

        if (filter.CareType is not null)
        {
            query = query.Where(c => c.CareType == filter.CareType);
        }

        if (filter.From is { } from)
        {
            query = query.Where(c => c.CareDate >= from);
        }

        if (filter.To is { } to)
        {
            query = query.Where(c => c.CareDate <= to);
        }

        query = (filter.Sort, filter.Desc) switch
        {
            (CareFilter.SortByCustomer, false) => query
                .OrderBy(c => c.Customer.CustomerName).ThenByDescending(c => c.CareDate),
            (CareFilter.SortByCustomer, true) => query
                .OrderByDescending(c => c.Customer.CustomerName).ThenByDescending(c => c.CareDate),
            (CareFilter.SortByCareType, false) => query
                .OrderBy(c => c.CareType).ThenByDescending(c => c.CareDate),
            (CareFilter.SortByCareType, true) => query
                .OrderByDescending(c => c.CareType).ThenByDescending(c => c.CareDate),
            (_, false) => query.OrderBy(c => c.CareDate).ThenBy(c => c.CareId),
            _ => query.OrderByDescending(c => c.CareDate).ThenByDescending(c => c.CareId),
        };

        var totalRows = await query.CountAsync(ct);

        var rows = await query
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(c => new CareLogRow(
                c.CareId,
                c.CareDate,
                c.CustomerId,
                c.Customer.CustomerName,
                c.EmployeeId,
                c.Employee!.FullName,
                c.CareType,
                c.Content,
                c.Result,
                c.SatisfactionScore,
                c.NextAppointmentDate))
            .ToListAsync(ct);

        return new CareSearchResult(rows, totalRows);
    }

    public async Task<CareTaskRow?> GetTaskAsync(int careId, CancellationToken ct = default) =>
        await db.VwMyCareTasks
            .AsNoTracking()
            .Where(v => v.CareId == careId)
            .Select(v => new CareTaskRow(
                v.CareId,
                v.CustomerId,
                v.CustomerName,
                v.Phone,
                v.Tier,
                v.AssignedEmployeeId,
                v.AssignedName,
                v.CareType,
                v.Content,
                v.ScheduledDate,
                v.DaysUntilDue,
                v.ScheduleStatus,
                v.ContractId,
                v.FeedbackId,
                v.ContactPersonId,
                v.ContactPersonName,
                v.RuleId,
                v.RuleName))
            .FirstOrDefaultAsync(ct);

    public async Task<int> CreateTaskAsync(
        CareTaskFormViewModel form, CancellationToken ct = default)
    {
        try
        {
            var rows = await db.Database
                .SqlQueryRaw<NewCareRow>(
                    "EXEC dbo.sp_AddCareTask @CustomerID = {0}, @AssignedEmployeeID = {1}, " +
                    "@CareType = {2}, @ScheduledDate = {3}, @Content = {4}, @ContractID = {5}, " +
                    "@ContactPersonID = {6}, @FeedbackID = {7}",
                    form.CustomerId!.Value,
                    form.AssignedEmployeeId!.Value,
                    form.CareType!,
                    form.ScheduledDate!.Value,
                    (object?)Trimmed(form.Content) ?? DBNull.Value,
                    (object?)form.ContractId ?? DBNull.Value,
                    (object?)form.ContactPersonId ?? DBNull.Value,
                    (object?)form.FeedbackId ?? DBNull.Value)
                .ToListAsync(ct);

            return rows.FirstOrDefault()?.CareId
                ?? throw new BusinessException("Error_Unexpected");
        }
        catch (Exception ex) when (ex is not BusinessException and not OperationCanceledException)
        {
            logger.LogWarning(ex, "Planning a care task failed.");
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task<int?> CompleteAsync(
        CareCompleteFormViewModel form, CancellationToken ct = default)
    {
        try
        {
            var rows = await db.Database
                .SqlQueryRaw<NextCareRow>(
                    "EXEC dbo.sp_CompleteCare @CareID = {0}, @EmployeeID = {1}, @Result = {2}, " +
                    "@Content = {3}, @SatisfactionScore = {4}, @NextScheduledDate = {5}, " +
                    "@NextCareType = {6}",
                    form.CareId,
                    form.EmployeeId,
                    form.Result!,
                    (object?)Trimmed(form.Content) ?? DBNull.Value,
                    (object?)form.SatisfactionScore ?? DBNull.Value,
                    (object?)form.NextScheduledDate ?? DBNull.Value,
                    (object?)form.NextCareType ?? DBNull.Value)
                .ToListAsync(ct);

            return rows.FirstOrDefault()?.NextCareId;
        }
        catch (Exception ex) when (ex is not BusinessException and not OperationCanceledException)
        {
            logger.LogWarning(ex, "Completing care task {CareID} failed.", form.CareId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task RescheduleAsync(
        CareRescheduleFormViewModel form, CancellationToken ct = default)
    {
        try
        {
            await db.Database.ExecuteSqlRawAsync(
                "EXEC dbo.sp_RescheduleCare @CareID = {0}, @NewDate = {1}, @AssignedEmployeeID = {2}",
                [form.CareId, form.ScheduledDate!.Value, (object?)form.AssignedEmployeeId ?? DBNull.Value],
                ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Rescheduling care task {CareID} failed.", form.CareId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task CancelAsync(
        CareCancelFormViewModel form, CancellationToken ct = default)
    {
        try
        {
            await db.Database.ExecuteSqlRawAsync(
                "EXEC dbo.sp_CancelCare @CareID = {0}, @Reason = {1}",
                [form.CareId, form.Reason!.Trim()],
                ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Cancelling care task {CareID} failed.", form.CareId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task<CareInsightsViewModel> GetInsightsAsync(CancellationToken ct = default)
    {
        try
        {
            var neglected = await db.VwNeglectedCustomers
                .AsNoTracking()
                .OrderByDescending(v => v.DaysOverLimit)
                .Select(v => new NeglectedCustomerRow(
                    v.CustomerId,
                    v.CustomerName,
                    v.Phone,
                    v.Tier,
                    v.OwnerName,
                    v.LastCareDate,
                    v.DaysSinceCare,
                    v.MaxDaysWithoutCare,
                    v.DaysOverLimit))
                .ToListAsync(ct);

            var health = await db.VwCustomerHealthTrends
                .AsNoTracking()
                .OrderBy(v => v.HealthScore)
                .Select(v => new CustomerHealthRow(
                    v.CustomerId,
                    v.CustomerName,
                    v.Tier,
                    null,
                    v.RecencyPart,
                    v.SatisfactionPart,
                    v.FeedbackPart,
                    v.ContractPart,
                    v.HealthScore,
                    v.HealthStatus,
                    v.ScoreChange,
                    v.PreviousSnapshotDate))
                .ToListAsync(ct);

            return new CareInsightsViewModel { Neglected = neglected, Health = health };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "The care insights could not be loaded.");
            return new CareInsightsViewModel
            {
                ErrorKey = Utils.TranslateSqlError(ex) ?? "Error_Unexpected"
            };
        }
    }

    public async Task<IReadOnlyList<CareBirthdayRow>> GetBirthdaysThisMonthAsync(
        CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);

        var rows = await db.Customers
            .AsNoTracking()
            .Where(c => c.IsActive
                     && c.DateOfBirth != null
                     && c.DateOfBirth.Value.Month == today.Month)
            .OrderBy(c => c.DateOfBirth!.Value.Day)
            .ThenBy(c => c.CustomerName)
            .Select(c => new
            {
                c.CustomerId,
                c.CustomerName,
                c.Phone,
                DateOfBirth = c.DateOfBirth!.Value
            })
            .ToListAsync(ct);

        return rows
            .Select(row =>
            {
                var thisYear = OccurrenceThisYear(row.DateOfBirth, today.Year);
                var next = thisYear < today ? OccurrenceThisYear(row.DateOfBirth, today.Year + 1) : thisYear;

                return new CareBirthdayRow(
                    row.CustomerId,
                    row.CustomerName,
                    row.Phone,
                    row.DateOfBirth,
                    next.Year - row.DateOfBirth.Year,
                    next.DayNumber - today.DayNumber);
            })
            .ToList();
    }

    /// <summary>29/02 in a common year is celebrated on 28/02, so the date always exists.</summary>
    private static DateOnly OccurrenceThisYear(DateOnly dateOfBirth, int year) =>
        dateOfBirth is { Month: 2, Day: 29 } && !DateTime.IsLeapYear(year)
            ? new DateOnly(year, 2, 28)
            : new DateOnly(year, dateOfBirth.Month, dateOfBirth.Day);

    public async Task<IReadOnlyList<CustomerOption>> GetCustomersAsync(CancellationToken ct = default) =>
        await LookupQueries.ActiveCustomersAsync(db, ct);

    public async Task<IReadOnlyList<EmployeeOption>> GetStaffAsync(CancellationToken ct = default) =>
        await LookupQueries.StaffAsync(db, ct);

    private static string? Trimmed(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
