using CcmWeb.Helpers;
using CcmWeb.Models.ViewModels;
using CcmWeb.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CcmWeb.Controllers;

/// <summary>
/// <c>/settings/payment</c> (design.md 6.12): a Manager keeps the bank catalogue and the company's
/// receiving accounts. The account that is both active and default is the one invoices point at.
/// </summary>
[Authorize(Roles = WorkConstants.Roles.Manager)]
public class PaymentSettingsController(
    IPaymentSettingsService payments,
    ILogger<PaymentSettingsController> logger) : Controller
{
    [HttpGet("/settings/payment")]
    public async Task<IActionResult> Index(CancellationToken ct) =>
        View(PaymentView, await payments.GetAsync(ct));

    [HttpPost("/settings/payment/accounts")]
    public async Task<IActionResult> Create(CompanyBankAccountForm form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return await IndexWithErrorAsync("Error_ValidationFailed", ct);

        try
        {
            await payments.CreateAsync(form, ct);
            TempData["MessageKey"] = "Payment_Created";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            return await IndexWithErrorAsync(ex.MessageKey, ct);
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("/settings/payment/accounts/{id:int}/update")]
    public async Task<IActionResult> Update(int id, CompanyBankAccountForm form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return await IndexWithErrorAsync("Error_ValidationFailed", ct);

        try
        {
            await payments.UpdateAsync(id, form, ct);
            TempData["MessageKey"] = "Payment_Updated";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            return await IndexWithErrorAsync(ex.MessageKey, ct);
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("/settings/payment/accounts/{id:int}/default")]
    public async Task<IActionResult> SetDefault(int id, CancellationToken ct)
    {
        try
        {
            await payments.SetDefaultAsync(id, ct);
            TempData["MessageKey"] = "Payment_DefaultSet";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            TempData["MessageKey"] = ex.MessageKey;
            TempData["MessageOk"] = false;
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("/settings/payment/accounts/{id:int}/toggle")]
    public async Task<IActionResult> Toggle(int id, bool active, CancellationToken ct)
    {
        try
        {
            await payments.SetActiveAsync(id, active, ct);
            TempData["MessageKey"] = active ? "Payment_Unlocked" : "Payment_Locked";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            TempData["MessageKey"] = ex.MessageKey;
            TempData["MessageOk"] = false;
        }

        logger.LogInformation("Employee {EmployeeID} set bank account {AccountID} active={Active}.",
            User.GetEmployeeID(), id, active);

        return RedirectToAction(nameof(Index));
    }

    private const string PaymentView = "~/Views/Settings/Payment.cshtml";

    private async Task<IActionResult> IndexWithErrorAsync(string errorKey, CancellationToken ct)
    {
        var model = await payments.GetAsync(ct);
        return View(PaymentView, new PaymentSettingsViewModel
        {
            Banks = model.Banks,
            Accounts = model.Accounts,
            ErrorKey = errorKey,
        });
    }
}
