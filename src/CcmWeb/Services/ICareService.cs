using CcmWeb.Models.ViewModels;

namespace CcmWeb.Services;

/// <summary>One page of the care log plus the number of matches before paging.</summary>
public sealed record CareSearchResult(IReadOnlyList<CareLogRow> Rows, int TotalRows);

/// <summary>
/// The care screens (design.md 6.10). File 07 turns <c>CARE</c> into a task with a lifecycle, so
/// nothing here writes the table directly: planning, completing, rescheduling and cancelling go
/// through <c>sp_AddCareTask</c>, <c>sp_CompleteCare</c>, <c>sp_RescheduleCare</c> and
/// <c>sp_CancelCare</c>. The schedule and "my tasks" are read from the views; the log lists only
/// completed work.
/// </summary>
public interface ICareService
{
    /// <summary>Planned tasks within seven days (<c>vw_CareSchedule</c>).</summary>
    Task<IReadOnlyList<CareScheduleRow>> GetScheduleAsync(CancellationToken ct = default);

    /// <summary>
    /// Open tasks for the "my tasks" tab (<c>vw_MyCareTasks</c>). With <paramref name="showAll"/> a
    /// Manager sees every open task instead of only their own.
    /// </summary>
    Task<CareMyTasksViewModel> GetMyTasksAsync(
        int? employeeId, string? role, bool showAll, CancellationToken ct = default);

    Task<IReadOnlyList<CareBirthdayRow>> GetBirthdaysThisMonthAsync(CancellationToken ct = default);

    Task<CareSearchResult> SearchLogAsync(CareFilter filter, CancellationToken ct = default);

    Task<CareTaskRow?> GetTaskAsync(int careId, CancellationToken ct = default);

    /// <summary>Plan a task; returns the new <c>CareID</c>.</summary>
    Task<int> CreateTaskAsync(CareTaskFormViewModel form, CancellationToken ct = default);

    /// <summary>Finish a task; returns the id of the next task when one was planned.</summary>
    Task<int?> CompleteAsync(CareCompleteFormViewModel form, CancellationToken ct = default);

    Task RescheduleAsync(CareRescheduleFormViewModel form, CancellationToken ct = default);

    Task CancelAsync(CareCancelFormViewModel form, CancellationToken ct = default);

    Task<CareInsightsViewModel> GetInsightsAsync(CancellationToken ct = default);

    Task<IReadOnlyList<CustomerOption>> GetCustomersAsync(CancellationToken ct = default);

    Task<IReadOnlyList<EmployeeOption>> GetStaffAsync(CancellationToken ct = default);
}
