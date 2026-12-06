using CcmWeb.Helpers;
using CcmWeb.Models.ViewModels;
using CcmWeb.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CcmWeb.Controllers;

[Authorize]
public class ContractsController(
    IContractService contracts,
    IContractFileService files,
    IPaymentSettingsService payments,
    ILogger<ContractsController> logger) : Controller
{
    [HttpGet("/contracts")]
    public async Task<IActionResult> Index(
        string? q,
        string? status,
        int? staff,
        DateOnly? from,
        DateOnly? to,
        bool expiring = false,
        string? sort = null,
        bool desc = false,
        int? page = null,
        int? pageSize = null,
        CancellationToken ct = default)
    {
        var filter = new ContractFilter
        {
            Q = string.IsNullOrWhiteSpace(q) ? null : q.Trim(),
            Status = WorkConstants.ContractStatus.All.Contains(status ?? string.Empty) ? status : null,
            Staff = staff,
            From = from,
            To = to,
            Expiring = expiring,
            Sort = Utils.SanitiseSort(sort, ContractFilter.SortFields, ContractFilter.SortBySignDate),
            Desc = desc,
            Page = Utils.SanitisePage(page),
            PageSize = pageSize is null
                ? WorkConstants.Settings.DefaultPageSize
                : Utils.SanitisePageSize(pageSize),
        };

        try
        {
            var result = await contracts.SearchAsync(filter, ct);
            return View(new ContractListViewModel
            {
                Filter = filter,
                Rows = result.Rows,
                TotalRows = result.TotalRows,
                Staff = await contracts.GetStaffAsync(ct),
            });
        }
        catch (BusinessException ex)
        {
            logger.LogWarning(ex, "The contract list could not be loaded.");
            return View(new ContractListViewModel
            {
                Filter = filter,
                ErrorKey = ex.MessageKey,
                Staff = await contracts.GetStaffAsync(ct),
            });
        }
    }

    [HttpGet("/contracts/create")]
    [Authorize(Roles = $"{WorkConstants.Roles.Manager},{WorkConstants.Roles.Sales}")]
    public async Task<IActionResult> Create(CancellationToken ct) =>
        View(new ContractFormViewModel
        {
            Customers = await contracts.GetCustomersAsync(ct),
            Staff = await contracts.GetStaffAsync(ct),
            Products = await contracts.GetProductsAsync(ct),
            EmployeeId = User.GetEmployeeID(),
            SignDate = DateOnly.FromDateTime(DateTime.Today),
            EndDate = DateOnly.FromDateTime(DateTime.Today.AddMonths(12)),
        });

    [HttpPost("/contracts/create")]
    [Authorize(Roles = $"{WorkConstants.Roles.Manager},{WorkConstants.Roles.Sales}")]
    public async Task<IActionResult> Create(ContractFormViewModel model, CancellationToken ct)
    {
        // Parse the lines from the hidden JSON field.
        model.Lines = ContractRules.ParseLines(model.LinesJson);

        if (model.Lines.Count == 0)
        {
            ModelState.AddModelError("LinesJson", "Error_ContractHasNoLines");
        }
        else if (ContractRules.HasDuplicateProduct(model.Lines))
        {
            ModelState.AddModelError("LinesJson", "Error_ProductDuplicated");
        }

        if (!ModelState.IsValid)
        {
            await BackToFormAsync(model, ct);
            return View(model);
        }

        try
        {
            var id = await contracts.CreateAsync(model, ct);
            logger.LogInformation("Employee {EmployeeID} created contract {ContractID}.",
                User.GetEmployeeID(), id);
            TempData["MessageKey"] = "Contract_Created";
            TempData["MessageOk"] = true;
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (BusinessException ex)
        {
            logger.LogWarning(ex, "Creating a contract failed.");
            ModelState.AddModelError(string.Empty, ex.MessageKey);
            await BackToFormAsync(model, ct);
            return View(model);
        }
    }

    [HttpGet("/contracts/{id:int}")]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var detail = await contracts.GetDetailAsync(id, ct);
        return detail is null ? NotFound() : View(detail);
    }

    [HttpGet("/contracts/{id:int}/invoice")]
    public async Task<IActionResult> Invoice(int id, CancellationToken ct)
    {
        var detail = await contracts.GetDetailAsync(id, ct);
        if (detail?.Invoice is not { } invoice) return NotFound();

        var bank = await payments.GetDefaultAccountAsync(ct);

        // A QR only makes sense while the invoice is open; a paid one is history.
        var qrPayload = bank is not null && invoice.Status == WorkConstants.InvoiceStatus.Issued
            ? VietQr.BuildPayload(bank.BankBin, bank.AccountNumber, invoice.TotalAmount, invoice.InvoiceNo)
            : null;

        return View(new InvoicePageViewModel
        {
            ContractId = detail.Header.ContractId,
            Invoice = invoice,
            CustomerName = detail.Header.CustomerName,
            Bank = bank,
            QrPayload = qrPayload,
            CanDecidePayment = User.IsInRole(WorkConstants.Roles.Manager)
                && detail.Header.Status == WorkConstants.ContractStatus.PaymentSubmitted
                && invoice.PaymentStatus == WorkConstants.PaymentStatus.Submitted,
        });
    }

    [HttpPost("/contracts/{id:int}/send")]
    [Authorize(Roles = $"{WorkConstants.Roles.Manager},{WorkConstants.Roles.Sales}")]
    public async Task<IActionResult> Send(int id, CancellationToken ct)
    {
        try
        {
            await contracts.SendAsync(id, User.GetEmployeeID(), ct);
            TempData["MessageKey"] = "Contract_Sent";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            TempData["MessageKey"] = ex.MessageKey;
            TempData["MessageOk"] = false;
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("/contracts/{id:int}/invoice")]
    [Authorize(Roles = $"{WorkConstants.Roles.Manager},{WorkConstants.Roles.Sales}")]
    public async Task<IActionResult> IssueInvoice(int id, CancellationToken ct)
    {
        try
        {
            await contracts.IssueInvoiceAsync(id, User.GetEmployeeID(), ct);
            TempData["MessageKey"] = "Contract_InvoiceIssued";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            TempData["MessageKey"] = ex.MessageKey;
            TempData["MessageOk"] = false;
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("/contracts/{id:int}/confirm-payment")]
    [Authorize(Roles = WorkConstants.Roles.Manager)]
    public async Task<IActionResult> ConfirmPayment(int id, CancellationToken ct)
    {
        try
        {
            await contracts.ConfirmPaymentAsync(id, User.GetEmployeeID() ?? 0, ct);
            TempData["MessageKey"] = "Contract_PaymentConfirmed";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            TempData["MessageKey"] = ex.MessageKey;
            TempData["MessageOk"] = false;
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("/contracts/{id:int}/reject-payment")]
    [Authorize(Roles = WorkConstants.Roles.Manager)]
    public async Task<IActionResult> RejectPayment(int id, string? reason, CancellationToken ct)
    {
        try
        {
            await contracts.RejectPaymentAsync(id, User.GetEmployeeID() ?? 0, reason ?? string.Empty, ct);
            TempData["MessageKey"] = "Contract_PaymentRejected";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            TempData["MessageKey"] = ex.MessageKey;
            TempData["MessageOk"] = false;
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("/contracts/{id:int}/renew")]
    [Authorize(Roles = $"{WorkConstants.Roles.Manager},{WorkConstants.Roles.Sales}")]
    public async Task<IActionResult> Renew(int id, DateOnly newEndDate, CancellationToken ct)
    {
        try
        {
            await contracts.RenewAsync(id, newEndDate, ct);
            TempData["MessageKey"] = "Contract_Renewed";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            TempData["MessageKey"] = ex.MessageKey;
            TempData["MessageOk"] = false;
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("/contracts/{id:int}/cancel")]
    [Authorize(Roles = $"{WorkConstants.Roles.Manager},{WorkConstants.Roles.Sales}")]
    public async Task<IActionResult> Cancel(int id, string? reason, CancellationToken ct)
    {
        try
        {
            await contracts.CancelAsync(id, reason, ct);
            TempData["MessageKey"] = "Contract_Cancelled";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            TempData["MessageKey"] = ex.MessageKey;
            TempData["MessageOk"] = false;
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    // ------------------------------------------------------------------ attachments (M15, file 08)
    // A Manager or a Sales member uploads and removes; Support only reads (matrix in
    // requirements.md 5). The bytes never reach a Razor view, only the download response.

    [HttpPost("/contracts/{id:int}/files")]
    [Authorize(Roles = $"{WorkConstants.Roles.Manager},{WorkConstants.Roles.Sales}")]
    public async Task<IActionResult> UploadFile(int id, IFormFile? file, CancellationToken ct)
    {
        try
        {
            if (file is null) throw new BusinessException("Error_ContractFileRequired");

            await files.UploadAsync(id, file, User.GetEmployeeID(), ct);
            TempData["MessageKey"] = "ContractFile_Uploaded";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            TempData["MessageKey"] = ex.MessageKey;
            TempData["MessageOk"] = false;
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet("/contracts/{id:int}/files/{fileId:int}")]
    public async Task<IActionResult> DownloadFile(int id, int fileId, CancellationToken ct)
    {
        var content = await files.GetAsync(id, fileId, ct: ct);
        return content is null ? NotFound() : Attachment(content);
    }

    [HttpPost("/contracts/{id:int}/files/{fileId:int}/delete")]
    [Authorize(Roles = $"{WorkConstants.Roles.Manager},{WorkConstants.Roles.Sales}")]
    public async Task<IActionResult> DeleteFile(int id, int fileId, CancellationToken ct)
    {
        try
        {
            await files.DeleteAsync(id, fileId, ct);
            TempData["MessageKey"] = "ContractFile_Deleted";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            TempData["MessageKey"] = ex.MessageKey;
            TempData["MessageOk"] = false;
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    /// <summary>
    /// Attachment response: always a download, never rendered. <c>nosniff</c> stops a browser from
    /// second-guessing the declared type of a file the user uploaded.
    /// </summary>
    internal FileContentResult Attachment(ContractFileContent content)
    {
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return new FileContentResult(content.Data, content.ContentType)
        {
            FileDownloadName = content.FileName,
        };
    }

    private async Task BackToFormAsync(ContractFormViewModel model, CancellationToken ct)
    {
        model.Customers = await contracts.GetCustomersAsync(ct);
        model.Staff = await contracts.GetStaffAsync(ct);
        model.Products = await contracts.GetProductsAsync(ct);
    }

}
