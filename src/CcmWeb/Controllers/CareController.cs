using CcmWeb.Helpers;
using CcmWeb.Models.ViewModels;
using CcmWeb.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CcmWeb.Controllers;

/// <summary>
/// The care screens (design.md 6.10). File 07 gives a care task a lifecycle, so the page has three
/// tabs: the seven-day schedule, the signed-in employee's open tasks ("việc của tôi") and the
/// completed log. Planning, completing, rescheduling and cancelling all go through the service,
/// which calls the procedures; the employee always comes from the claim.
/// </summary>
[Authorize]
public class CareController(
    ICareService care,
    ICareTypeService careTypes,
    IContactPersonService contactPeople,
    ISettingService settings,
    ILogger<CareController> logger) : Controller
{
    private const string ScheduleTab = "schedule";
    private const string MyTasksTab = "mine";
    private const string LogTab = "log";

    private const string StaffRoles =
        $"{WorkConstants.Roles.Manager},{WorkConstants.Roles.Support}";

    [HttpGet("/care")]
    public async Task<IActionResult> Index(
        string? tab,
        bool all = false,
        string? q = null,
        int? staff = null,
        string? type = null,
        string? status = null,
        DateOnly? from = null,
        DateOnly? to = null,
        string? sort = null,
        bool desc = true,
        int? page = null,
        int? pageSize = null,
        CancellationToken ct = default)
    {
        var openTab = tab switch
        {
            LogTab => LogTab,
            MyTasksTab => MyTasksTab,
            _ => ScheduleTab
        };

        var pageModel = new CarePageViewModel
        {
            Tab = openTab,
            CanManageTasks = User.IsInRole(WorkConstants.Roles.Manager)
                          || User.IsInRole(WorkConstants.Roles.Support)
        };

        try
        {
            pageModel = pageModel with
            {
                Schedule = new CareScheduleViewModel { Rows = await care.GetScheduleAsync(ct) }
            };
        }
        catch (BusinessException ex)
        {
            logger.LogWarning(ex, "The care schedule could not be loaded.");
            pageModel = pageModel with { ErrorKey = ex.MessageKey };
        }

        try
        {
            pageModel = pageModel with
            {
                MyTasks = await care.GetMyTasksAsync(
                    User.GetEmployeeID(), User.GetRole(), all, ct)
            };
        }
        catch (BusinessException ex)
        {
            logger.LogWarning(ex, "My care tasks could not be loaded.");
            pageModel = pageModel with { MyTasksErrorKey = ex.MessageKey };
        }

        try
        {
            pageModel = pageModel with { Birthdays = await care.GetBirthdaysThisMonthAsync(ct) };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The birthday block is optional: a failure hides it, it does not break the page.
            logger.LogError(ex, "The birthday reminder could not be loaded.");
        }

        if (openTab == LogTab)
        {
            var filter = new CareFilter
            {
                Q = string.IsNullOrWhiteSpace(q) ? null : q.Trim(),
                Staff = staff,
                CareType = string.IsNullOrWhiteSpace(type) ? null : type.Trim(),
                // Only a known value may narrow the log; anything else falls back to the default,
                // which is Done only (M16).
                Status = status switch
                {
                    WorkConstants.CareStatus.Planned => WorkConstants.CareStatus.Planned,
                    WorkConstants.CareStatus.Done => WorkConstants.CareStatus.Done,
                    WorkConstants.CareStatus.Cancelled => WorkConstants.CareStatus.Cancelled,
                    WorkConstants.CareStatus.FilterAll => WorkConstants.CareStatus.FilterAll,
                    _ => null
                },
                From = from,
                To = to,
                Sort = Utils.SanitiseSort(sort, CareFilter.SortFields, CareFilter.SortByCareDate),
                Desc = desc,
                Page = Utils.SanitisePage(page),
                PageSize = pageSize is null
                    ? await settings.GetPageSizeAsync(ct)
                    : Utils.SanitisePageSize(pageSize)
            };

            pageModel = pageModel with { Log = await LogViewAsync(filter, ct) };
        }

        return View(pageModel);
    }

    [HttpGet("/care/insights")]
    [Authorize(Roles = StaffRoles)]
    public async Task<IActionResult> Insights(CancellationToken ct) =>
        View(await care.GetInsightsAsync(ct));

    [HttpGet("/care/create")]
    [Authorize(Roles = StaffRoles)]
    public async Task<IActionResult> Create(int? customerId, string? returnUrl, CancellationToken ct) =>
        View(await BuildCreateFormAsync(new CareTaskFormViewModel
        {
            CustomerId = customerId,
            AssignedEmployeeId = User.GetEmployeeID(),
            ScheduledDate = DateOnly.FromDateTime(DateTime.Today),
            ReturnUrl = returnUrl
        }, ct));

    [HttpPost("/care/create")]
    [Authorize(Roles = StaffRoles)]
    public async Task<IActionResult> Create(CareTaskFormViewModel model, CancellationToken ct)
    {
        model = await BuildCreateFormAsync(model, ct);

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        try
        {
            var careId = await care.CreateTaskAsync(model, ct);
            logger.LogInformation("Employee {EmployeeID} planned care task {CareID}.",
                User.GetEmployeeID(), careId);

            TempData["MessageKey"] = "Care_TaskCreated";
            TempData["MessageOk"] = true;

            return RedirectLocal(model.ReturnUrl, "/care?tab=mine");
        }
        catch (BusinessException ex)
        {
            logger.LogWarning(ex, "Planning a care task failed.");
            AddBusinessError(ex.MessageKey);
            return View(model);
        }
    }

    [HttpGet("/care/{id:int}")]
    [Authorize(Roles = StaffRoles)]
    public async Task<IActionResult> Task(int id, CancellationToken ct)
    {
        var task = await care.GetTaskAsync(id, ct);

        if (task is null)
        {
            return NotFound();
        }

        var staff = await care.GetStaffAsync(ct);
        var types = await careTypes.GetActiveOptionsAsync(ct);

        return View(new CareTaskDetailsViewModel
        {
            Task = task,
            RequiresSurvey = types.FirstOrDefault(t => t.Name == task.CareType)?.RequiresSurvey == true,
            Complete = new CareCompleteFormViewModel
            {
                CareId = task.CareId,
                Task = task,
                CareTypes = types,
                NextCareType = task.CareType
            },
            Reschedule = new CareRescheduleFormViewModel
            {
                CareId = task.CareId,
                Task = task,
                ScheduledDate = task.ScheduledDate,
                AssignedEmployeeId = task.AssignedEmployeeId,
                Staff = staff
            },
            Cancel = new CareCancelFormViewModel { CareId = task.CareId, Task = task }
        });
    }

    [HttpPost("/care/{id:int}/complete")]
    [Authorize(Roles = StaffRoles)]
    public async Task<IActionResult> Complete(
        int id, CareCompleteFormViewModel model, string? returnUrl, CancellationToken ct)
    {
        model.CareId = id;
        model.EmployeeId = User.GetEmployeeID() ?? -1;

        if (!ModelState.IsValid)
        {
            TempData["MessageKey"] = FirstErrorKey();
            TempData["MessageOk"] = false;
            return RedirectToAction(nameof(Task), new { id });
        }

        try
        {
            var nextId = await care.CompleteAsync(model, ct);
            logger.LogInformation("Employee {EmployeeID} completed care task {CareID} (next {NextID}).",
                model.EmployeeId, id, nextId);

            TempData["MessageKey"] = nextId is null ? "Care_TaskCompleted" : "Care_TaskCompletedNext";
            TempData["MessageOk"] = true;

            return RedirectLocal(returnUrl, "/care?tab=mine");
        }
        catch (BusinessException ex)
        {
            logger.LogWarning(ex, "Completing care task {CareID} failed.", id);
            TempData["MessageKey"] = ex.MessageKey;
            TempData["MessageOk"] = false;
            return RedirectToAction(nameof(Task), new { id });
        }
    }

    [HttpPost("/care/{id:int}/reschedule")]
    [Authorize(Roles = StaffRoles)]
    public async Task<IActionResult> Reschedule(
        int id, CareRescheduleFormViewModel model, CancellationToken ct)
    {
        model.CareId = id;

        try
        {
            await care.RescheduleAsync(model, ct);
            TempData["MessageKey"] = "Care_TaskRescheduled";
            TempData["MessageOk"] = true;
            return RedirectToAction(nameof(Task), new { id });
        }
        catch (BusinessException ex)
        {
            logger.LogWarning(ex, "Rescheduling care task {CareID} failed.", id);
            TempData["MessageKey"] = ex.MessageKey;
            TempData["MessageOk"] = false;
            return RedirectToAction(nameof(Task), new { id });
        }
    }

    [HttpPost("/care/{id:int}/cancel")]
    [Authorize(Roles = StaffRoles)]
    public async Task<IActionResult> Cancel(
        int id, CareCancelFormViewModel model, CancellationToken ct)
    {
        model.CareId = id;

        try
        {
            await care.CancelAsync(model, ct);
            TempData["MessageKey"] = "Care_TaskCancelled";
            TempData["MessageOk"] = true;
            return Redirect("/care?tab=mine");
        }
        catch (BusinessException ex)
        {
            logger.LogWarning(ex, "Cancelling care task {CareID} failed.", id);
            TempData["MessageKey"] = ex.MessageKey;
            TempData["MessageOk"] = false;
            return RedirectToAction(nameof(Task), new { id });
        }
    }

    private async Task<CareTaskFormViewModel> BuildCreateFormAsync(
        CareTaskFormViewModel model, CancellationToken ct)
    {
        model.Customers = await care.GetCustomersAsync(ct);
        model.CareTypes = await careTypes.GetActiveOptionsAsync(ct);
        model.Staff = await care.GetStaffAsync(ct);

        if (model.CustomerId is { } customerId)
        {
            model.ContactPeople = await contactPeople.GetForCustomerAsync(customerId, ct);
        }

        return model;
    }

    private async Task<CareLogViewModel> LogViewAsync(CareFilter filter, CancellationToken ct)
    {
        try
        {
            var result = await care.SearchLogAsync(filter, ct);

            return new CareLogViewModel
            {
                Filter = filter,
                Rows = result.Rows,
                TotalRows = result.TotalRows,
                Staff = await care.GetStaffAsync(ct),
                CareTypes = await careTypes.GetActiveOptionsAsync(ct)
            };
        }
        catch (BusinessException ex)
        {
            logger.LogWarning(ex, "The care log could not be loaded.");

            return new CareLogViewModel
            {
                Filter = filter,
                ErrorKey = ex.MessageKey,
                CareTypes = await careTypes.GetActiveOptionsAsync(ct)
            };
        }
    }

    private string FirstErrorKey() =>
        ModelState.Values
            .SelectMany(value => value.Errors)
            .Select(error => error.ErrorMessage)
            .FirstOrDefault(message => !string.IsNullOrWhiteSpace(message))
        ?? "Error_Unexpected";

    private void AddBusinessError(string messageKey) =>
        ModelState.AddModelError(
            messageKey switch
            {
                "Error_DateInPast" => nameof(CareTaskFormViewModel.ScheduledDate),
                "Error_CareTypeInvalid" or "Error_CareTypeNotFound" => nameof(CareTaskFormViewModel.CareType),
                "Error_ContactPersonInvalid" => nameof(CareTaskFormViewModel.ContactPersonId),
                "Error_CustomerNotFound" or "Error_CustomerNotActive" => nameof(CareTaskFormViewModel.CustomerId),
                "Error_LinkWrongCustomer" => nameof(CareTaskFormViewModel.ContractId),
                _ => string.Empty
            },
            messageKey);

    /// <summary>Only a local address is accepted, so a crafted returnUrl cannot leave the site.</summary>
    private IActionResult RedirectLocal(string? returnUrl, string fallback) =>
        returnUrl is not null && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : Redirect(fallback);
}
