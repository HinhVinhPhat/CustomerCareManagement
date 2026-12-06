using CcmWeb.Helpers;
using CcmWeb.Models.ViewModels;
using CcmWeb.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CcmWeb.Controllers;

/// <summary>
/// <c>/admin/care-types</c> (design.md 6.13, M09): a Manager keeps the care type catalogue the care
/// form offers. A type is locked instead of deleted because <c>CARE</c> keeps referencing it.
/// </summary>
[Authorize(Roles = WorkConstants.Roles.Manager)]
public class AdminCareTypesController(
    ICareTypeService careTypes,
    ILogger<AdminCareTypesController> logger) : Controller
{
    private const string ViewPath = "~/Views/Admin/CareTypes.cshtml";

    [HttpGet("/admin/care-types")]
    public async Task<IActionResult> Index(CancellationToken ct) =>
        View(ViewPath, new CareTypeListViewModel { Rows = await careTypes.GetAllAsync(ct) });

    [HttpPost("/admin/care-types/create")]
    public async Task<IActionResult> Create(CareTypeFormViewModel form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return await IndexWithErrorAsync("Error_ValidationFailed", ct);

        try
        {
            var id = await careTypes.CreateAsync(form, ct);
            logger.LogInformation("Employee {EmployeeID} created care type {CareTypeID}.",
                User.GetEmployeeID(), id);

            TempData["MessageKey"] = "CareType_Created";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            return await IndexWithErrorAsync(ex.MessageKey, ct);
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("/admin/care-types/{id:int}/update")]
    public async Task<IActionResult> Update(int id, CareTypeFormViewModel form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return await IndexWithErrorAsync("Error_ValidationFailed", ct);

        try
        {
            await careTypes.UpdateAsync(id, form, ct);
            logger.LogInformation("Employee {EmployeeID} updated care type {CareTypeID}.",
                User.GetEmployeeID(), id);

            TempData["MessageKey"] = "CareType_Saved";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            return await IndexWithErrorAsync(ex.MessageKey, ct);
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("/admin/care-types/{id:int}/toggle")]
    public async Task<IActionResult> Toggle(int id, bool active, CancellationToken ct)
    {
        try
        {
            await careTypes.SetActiveAsync(id, active, ct);
            logger.LogInformation("Employee {EmployeeID} set care type {CareTypeID} active={Active}.",
                User.GetEmployeeID(), id, active);

            TempData["MessageKey"] = active ? "CareType_Unlocked" : "CareType_Locked";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            TempData["MessageKey"] = ex.MessageKey;
            TempData["MessageOk"] = false;
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> IndexWithErrorAsync(string errorKey, CancellationToken ct) =>
        View(ViewPath, new CareTypeListViewModel
        {
            Rows = await careTypes.GetAllAsync(ct),
            ErrorKey = errorKey,
        });
}
