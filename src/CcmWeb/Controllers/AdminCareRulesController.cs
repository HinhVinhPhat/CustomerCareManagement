using CcmWeb.Helpers;
using CcmWeb.Models.ViewModels;
using CcmWeb.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CcmWeb.Controllers;

/// <summary>
/// <c>/admin/care-rules</c> (M15): a Manager keeps the rule engine, the tier care interval and the
/// feedback SLA without editing SQL. The three tables have no trigger, so the screen writes them
/// through <see cref="ICareConfigService"/>; a rule that already generated a task is never rewritten.
/// </summary>
[Authorize(Roles = WorkConstants.Roles.Manager)]
public class AdminCareRulesController(
    ICareConfigService config,
    ILogger<AdminCareRulesController> logger) : Controller
{
    private const string ViewPath = "~/Views/Admin/CareRules.cshtml";

    [HttpGet("/admin/care-rules")]
    public async Task<IActionResult> Index(CancellationToken ct) =>
        View(ViewPath, await config.GetAsync(ct));

    [HttpPost("/admin/care-rules/create")]
    public async Task<IActionResult> Create(CareRuleFormViewModel form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return await IndexWithErrorAsync(null, ct, form);

        try
        {
            var id = await config.CreateRuleAsync(form, ct);
            logger.LogInformation("Employee {EmployeeID} created care rule {RuleID}.",
                User.GetEmployeeID(), id);
            TempData["MessageKey"] = "CareRule_Created";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            return await IndexWithErrorAsync(ex.MessageKey, ct, form);
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("/admin/care-rules/{id:int}/update")]
    public async Task<IActionResult> Update(int id, CareRuleFormViewModel form, CancellationToken ct)
    {
        form.RuleId = id;
        if (!ModelState.IsValid) return await IndexWithErrorAsync(null, ct, form);

        try
        {
            await config.UpdateRuleAsync(id, form, ct);
            logger.LogInformation("Employee {EmployeeID} updated care rule {RuleID}.",
                User.GetEmployeeID(), id);
            TempData["MessageKey"] = "CareRule_Saved";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            return await IndexWithErrorAsync(ex.MessageKey, ct, form);
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("/admin/care-rules/{id:int}/toggle")]
    public async Task<IActionResult> Toggle(int id, bool active, CancellationToken ct)
    {
        try
        {
            await config.SetRuleActiveAsync(id, active, ct);
            logger.LogInformation("Employee {EmployeeID} set care rule {RuleID} active={Active}.",
                User.GetEmployeeID(), id, active);
            TempData["MessageKey"] = active ? "CareRule_Enabled" : "CareRule_Disabled";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            TempData["MessageKey"] = ex.MessageKey;
            TempData["MessageOk"] = false;
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("/admin/care-rules/policies")]
    public async Task<IActionResult> Policies(CarePolicyFormViewModel form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return await IndexWithErrorAsync(FirstErrorKey(), ct);

        try
        {
            await config.UpdatePoliciesAsync(form, ct);
            logger.LogInformation("Employee {EmployeeID} updated the tier care intervals.",
                User.GetEmployeeID());
            TempData["MessageKey"] = "CarePolicy_Saved";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            return await IndexWithErrorAsync(ex.MessageKey, ct);
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("/admin/care-rules/sla")]
    public async Task<IActionResult> Slas(SlaPolicyFormViewModel form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return await IndexWithErrorAsync(FirstErrorKey(), ct);

        try
        {
            await config.UpdateSlasAsync(form, ct);
            logger.LogInformation("Employee {EmployeeID} updated the feedback SLA.", User.GetEmployeeID());
            TempData["MessageKey"] = "SlaPolicy_Saved";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            return await IndexWithErrorAsync(ex.MessageKey, ct);
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("/admin/care-rules/run")]
    public async Task<IActionResult> Run(CancellationToken ct)
    {
        try
        {
            await config.RunJobsAsync(ct);
            logger.LogInformation("Employee {EmployeeID} ran the care jobs by hand.", User.GetEmployeeID());
            TempData["MessageKey"] = "CareRule_JobsRun";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            TempData["MessageKey"] = ex.MessageKey;
            TempData["MessageOk"] = false;
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> IndexWithErrorAsync(
        string? errorKey,
        CancellationToken ct,
        CareRuleFormViewModel? form = null)
    {
        var model = await config.GetAsync(ct);

        // Field errors come back as resource keys (the attributes put a key in ErrorMessage); the
        // dialog prints each one under its field instead of a single banner at the top.
        var errors = new Dictionary<string, string>(StringComparer.Ordinal);
        if (form is not null)
        {
            foreach (var entry in ModelState)
            {
                var message = entry.Value.Errors
                    .Select(error => error.ErrorMessage)
                    .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
                if (message is not null)
                {
                    errors[entry.Key] = message;
                }
            }
        }

        return View(ViewPath, new CareConfigViewModel
        {
            Rules = model.Rules,
            Policies = model.Policies,
            Slas = model.Slas,
            CareTypes = model.CareTypes,
            ErrorKey = errorKey,
            RuleForm = form,
            OpenRuleDialog = form is not null,
            RuleErrors = errors,
        });
    }

    /// <summary>
    /// The most useful message the model produced. ModelState errors carry resource keys (the
    /// attributes put a key in ErrorMessage), so the page shows the real reason instead of a generic
    /// "the data is not valid" - for example an offset with the wrong sign for the chosen event.
    /// </summary>
    private string FirstErrorKey()
    {
        var key = ModelState.Values
            .SelectMany(value => value.Errors)
            .Select(error => error.ErrorMessage)
            .FirstOrDefault(message => !string.IsNullOrWhiteSpace(message));

        return string.IsNullOrWhiteSpace(key) ? "Error_ValidationFailed" : key;
    }
}
