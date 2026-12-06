using CcmWeb.Helpers;
using CcmWeb.Models.ViewModels;
using CcmWeb.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace CcmWeb.Controllers;

/// <summary>
/// The customer portal (M09). Only a <c>CUSTOMER_ACCOUNT</c> cookie may enter; every query is limited
/// to the <c>customerID</c> claim, so a customer can never read or change another customer's rows.
/// </summary>
[Authorize(Roles = WorkConstants.Roles.Customer)]
public class PortalController(
    ICustomerPortalService portal,
    IContractFileService contractFiles,
    ISurveyService surveys,
    IPaymentSettingsService payments,
    IChatService chat,
    IStringLocalizer<SharedResource> localizer,
    IWebHostEnvironment env,
    ILogger<PortalController> logger) : Controller
{
    private static readonly string[] ProofExtensions = [".jpg", ".jpeg", ".png", ".pdf"];
    private const long ProofMaxBytes = 5 * 1024 * 1024;

    [HttpGet("/portal")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (User.GetCustomerID() is not { } customerId)
        {
            return Forbid();
        }

        var name = User.GetDisplayName();
        var model = new PortalHomeViewModel { CustomerName = name };

        try
        {
            var contracts = await portal.GetContractsAsync(customerId, ct);
            var requests = await portal.GetRequestsAsync(customerId, ct);

            model = new PortalHomeViewModel
            {
                CustomerName = name,
                Overview = await portal.GetOverviewAsync(customerId, ct),
                Todo = await portal.GetTodoAsync(customerId, ct),
                // The home page shows a short look; the full lists live in their own tabs.
                Contracts = contracts.Take(WorkConstants.Portal.RecentItemCount).ToList(),
                Requests = requests
                    .Where(r => r.Status is WorkConstants.ServiceRequestStatus.New or WorkConstants.ServiceRequestStatus.InProgress)
                    .Take(WorkConstants.Portal.RecentItemCount)
                    .ToList()
            };
        }
        catch (BusinessException ex)
        {
            // A list that could not be read is not an empty list.
            logger.LogWarning(ex, "The portal home could not be loaded for customer {CustomerID}.", customerId);
            model = new PortalHomeViewModel { CustomerName = name, ErrorKey = ex.MessageKey };
        }

        return View("~/Views/Portal/Index.cshtml", model);
    }

    [HttpGet("/portal/contracts")]
    public async Task<IActionResult> Contracts(CancellationToken ct)
    {
        if (User.GetCustomerID() is not { } customerId)
        {
            return Forbid();
        }

        var model = new PortalContractsViewModel();

        try
        {
            model = new PortalContractsViewModel { Contracts = await portal.GetContractsAsync(customerId, ct) };
        }
        catch (BusinessException ex)
        {
            logger.LogWarning(ex, "The portal contracts could not be loaded for customer {CustomerID}.", customerId);
            model = new PortalContractsViewModel { ErrorKey = ex.MessageKey };
        }

        return View("~/Views/Portal/Contracts.cshtml", model);
    }

    [HttpGet("/portal/contracts/{id:int}")]
    public async Task<IActionResult> Contract(int id, CancellationToken ct)
    {
        if (User.GetCustomerID() is not { } customerId)
        {
            return Forbid();
        }

        var detail = await portal.GetContractDetailAsync(customerId, id, ct);
        if (detail is null)
        {
            return NotFound();
        }

        // The QR only exists while the invoice is open; a closed one is history.
        var bank = detail.Header.Status == WorkConstants.ContractStatus.AwaitingPayment
            ? await payments.GetDefaultAccountAsync(ct)
            : null;
        var qrPayload = bank is not null && detail.Invoice is { Status: WorkConstants.InvoiceStatus.Issued } invoice
            ? VietQr.BuildPayload(bank.BankBin, bank.AccountNumber, invoice.TotalAmount, invoice.InvoiceNo)
            : null;

        return View("~/Views/Portal/Contract.cshtml", new PortalContractDetailViewModel
        {
            Detail = detail,
            Bank = bank,
            QrPayload = qrPayload,
        });
    }

    [HttpGet("/portal/contracts/{id:int}/files/{fileId:int}")]
    public async Task<IActionResult> ContractFile(int id, int fileId, CancellationToken ct)
    {
        if (User.GetCustomerID() is not { } customerId)
        {
            return Forbid();
        }

        // Passing the customer id makes the service prove the contract belongs to them; a mismatch is
        // simply "not found", so the portal never confirms that another customer's contract exists.
        var content = await contractFiles.GetAsync(id, fileId, customerId, ct);
        if (content is null)
        {
            return NotFound();
        }

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return new FileContentResult(content.Data, content.ContentType)
        {
            FileDownloadName = content.FileName,
        };
    }

    [HttpPost("/portal/contracts/{id:int}/respond")]
    public async Task<IActionResult> Respond(int id, bool accept, string? reason, CancellationToken ct)
    {
        if (User.GetCustomerID() is not { } customerId)
        {
            return Forbid();
        }

        try
        {
            await portal.RespondAsync(customerId, id, accept, reason, ct);
            TempData["MessageKey"] = accept ? "Portal_RespondAccepted" : "Portal_RespondRejected";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            TempData["MessageKey"] = ex.MessageKey;
            TempData["MessageOk"] = false;
        }

        return Redirect($"/portal/contracts/{id}");
    }

    [HttpPost("/portal/contracts/{id:int}/payment")]
    public async Task<IActionResult> SubmitPayment(int id, IFormFile? proof, CancellationToken ct)
    {
        if (User.GetCustomerID() is not { } customerId)
        {
            return Forbid();
        }

        var errorKey = ValidateProof(proof, out var extension);
        if (errorKey is not null)
        {
            TempData["MessageKey"] = errorKey;
            TempData["MessageOk"] = false;
            return Redirect($"/portal/contracts/{id}");
        }

        // Stored outside wwwroot under a generated name, like the staff upload path expects.
        var storedName = $"{Guid.NewGuid():N}{extension}";
        var folder = Path.Combine(env.ContentRootPath, "App_Data", "payment-proofs");
        Directory.CreateDirectory(folder);
        var fullPath = Path.Combine(folder, storedName);

        await using (var stream = System.IO.File.Create(fullPath))
        {
            await proof!.CopyToAsync(stream, ct);
        }

        try
        {
            await portal.SubmitPaymentAsync(customerId, id, storedName, proof.FileName, ct);
            TempData["MessageKey"] = "Portal_PaymentSubmitted";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            // The row was never written, so the uploaded file would be an orphan.
            System.IO.File.Delete(fullPath);
            TempData["MessageKey"] = ex.MessageKey;
            TempData["MessageOk"] = false;
        }

        return Redirect($"/portal/contracts/{id}");
    }

    [HttpGet("/portal/requests")]
    public async Task<IActionResult> Requests(CancellationToken ct)
    {
        if (User.GetCustomerID() is not { } customerId)
        {
            return Forbid();
        }

        var model = new PortalRequestsViewModel();

        try
        {
            model = new PortalRequestsViewModel { Requests = await portal.GetRequestsAsync(customerId, ct) };
        }
        catch (BusinessException ex)
        {
            logger.LogWarning(ex, "The portal requests could not be loaded for customer {CustomerID}.", customerId);
            model = new PortalRequestsViewModel { ErrorKey = ex.MessageKey };
        }

        return View("~/Views/Portal/Requests.cshtml", model);
    }

    [HttpGet("/portal/requests/create")]
    public async Task<IActionResult> CreateRequest(CancellationToken ct)
    {
        if (User.GetCustomerID() is not { } customerId)
        {
            return Forbid();
        }

        return View("~/Views/Portal/RequestCreate.cshtml", await BuildRequestFormAsync(customerId, ct));
    }

    [HttpPost("/portal/requests/create")]
    public async Task<IActionResult> CreateRequest(PortalRequestFormViewModel model, CancellationToken ct)
    {
        if (User.GetCustomerID() is not { } customerId)
        {
            return Forbid();
        }

        if (!ModelState.IsValid)
        {
            return View("~/Views/Portal/RequestCreate.cshtml", await BuildRequestFormAsync(customerId, ct, model));
        }

        try
        {
            await portal.CreateRequestAsync(customerId, model, ct);
            TempData["MessageKey"] = "Portal_Request_Created";
            TempData["MessageOk"] = true;
            return Redirect("/portal/requests");
        }
        catch (BusinessException ex)
        {
            ModelState.AddModelError(string.Empty, ex.MessageKey);
            return View("~/Views/Portal/RequestCreate.cshtml", await BuildRequestFormAsync(customerId, ct, model));
        }
    }

    [HttpGet("/portal/requests/{id:int}")]
    public async Task<IActionResult> RequestDetail(int id, CancellationToken ct)
    {
        if (User.GetCustomerID() is not { } customerId)
        {
            return Forbid();
        }

        var request = await portal.GetRequestAsync(customerId, id, ct);
        return request is null ? NotFound() : View("~/Views/Portal/RequestDetail.cshtml", request);
    }

    [HttpPost("/portal/requests/{id:int}/cancel")]
    public async Task<IActionResult> CancelRequest(int id, CancellationToken ct)
    {
        if (User.GetCustomerID() is not { } customerId)
        {
            return Forbid();
        }

        try
        {
            await portal.CancelRequestAsync(customerId, id, ct);
            TempData["MessageKey"] = "Portal_Request_Cancelled";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            TempData["MessageKey"] = ex.MessageKey;
            TempData["MessageOk"] = false;
        }

        return Redirect("/portal/requests");
    }

    [HttpGet("/portal/feedbacks")]
    public async Task<IActionResult> Feedbacks(CancellationToken ct)
    {
        if (User.GetCustomerID() is not { } customerId)
        {
            return Forbid();
        }

        var model = new PortalFeedbacksViewModel();

        try
        {
            model = new PortalFeedbacksViewModel { Feedbacks = await portal.GetFeedbacksAsync(customerId, ct) };
        }
        catch (BusinessException ex)
        {
            logger.LogWarning(ex, "The portal feedbacks could not be loaded for customer {CustomerID}.", customerId);
            model = new PortalFeedbacksViewModel { ErrorKey = ex.MessageKey };
        }

        return View("~/Views/Portal/Feedbacks.cshtml", model);
    }

    [HttpGet("/portal/feedbacks/create")]
    public async Task<IActionResult> CreateFeedback(CancellationToken ct)
    {
        if (User.GetCustomerID() is not { } customerId)
        {
            return Forbid();
        }

        return View("~/Views/Portal/FeedbackCreate.cshtml", await BuildFeedbackFormAsync(customerId, ct));
    }

    [HttpPost("/portal/feedbacks/create")]
    public async Task<IActionResult> CreateFeedback(PortalFeedbackFormViewModel model, CancellationToken ct)
    {
        if (User.GetCustomerID() is not { } customerId)
        {
            return Forbid();
        }

        if (!ModelState.IsValid)
        {
            return View("~/Views/Portal/FeedbackCreate.cshtml", await BuildFeedbackFormAsync(customerId, ct, model));
        }

        try
        {
            await portal.CreateFeedbackAsync(customerId, model, ct);
            TempData["MessageKey"] = "Portal_Feedback_Created";
            TempData["MessageOk"] = true;
            return Redirect("/portal/feedbacks");
        }
        catch (BusinessException ex)
        {
            ModelState.AddModelError(string.Empty, ex.MessageKey);
            return View("~/Views/Portal/FeedbackCreate.cshtml", await BuildFeedbackFormAsync(customerId, ct, model));
        }
    }

    [HttpGet("/portal/care")]
    public async Task<IActionResult> Care(CancellationToken ct)
    {
        if (User.GetCustomerID() is not { } customerId)
        {
            return Forbid();
        }

        var model = new PortalCaresViewModel();

        try
        {
            model = new PortalCaresViewModel { Cares = await portal.GetCaresAsync(customerId, ct) };
        }
        catch (BusinessException ex)
        {
            logger.LogWarning(ex, "The portal care history could not be loaded for customer {CustomerID}.", customerId);
            model = new PortalCaresViewModel { ErrorKey = ex.MessageKey };
        }

        return View("~/Views/Portal/Cares.cshtml", model);
    }

    [HttpGet("/portal/surveys")]
    public async Task<IActionResult> Surveys(CancellationToken ct)
    {
        if (User.GetCustomerID() is not { } customerId)
        {
            return Forbid();
        }

        var model = new PortalSurveysViewModel();

        try
        {
            model = await surveys.GetForCustomerAsync(customerId, ct);
        }
        catch (BusinessException ex)
        {
            logger.LogWarning(ex, "The portal surveys could not be loaded for customer {CustomerID}.", customerId);
            model = new PortalSurveysViewModel { ErrorKey = ex.MessageKey };
        }

        return View("~/Views/Portal/Surveys.cshtml", model);
    }

    [HttpGet("/portal/surveys/{careId:int}")]
    public async Task<IActionResult> Survey(int careId, CancellationToken ct)
    {
        if (User.GetCustomerID() is not { } customerId)
        {
            return Forbid();
        }

        var pending = await surveys.GetPendingAsync(customerId, careId, ct);
        if (pending is null)
        {
            // Already answered or not this customer's task: no page to show.
            return NotFound();
        }

        return View("~/Views/Portal/Survey.cshtml", new SurveyFormViewModel
        {
            CareId = careId,
            Survey = pending
        });
    }

    [HttpPost("/portal/surveys/{careId:int}")]
    public async Task<IActionResult> Survey(int careId, SurveyFormViewModel model, CancellationToken ct)
    {
        if (User.GetCustomerID() is not { } customerId)
        {
            return Forbid();
        }

        // The id comes from the address, never from the form.
        model.CareId = careId;

        var pending = await surveys.GetPendingAsync(customerId, careId, ct);
        if (pending is null)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            return View("~/Views/Portal/Survey.cshtml", new SurveyFormViewModel
            {
                CareId = careId,
                CsatScore = model.CsatScore,
                NpsScore = model.NpsScore,
                Comment = model.Comment,
                Survey = pending
            });
        }

        try
        {
            await surveys.SubmitAsync(customerId, model, ct);
            TempData["MessageKey"] = "Portal_Survey_Thanks";
            TempData["MessageOk"] = true;
            return Redirect("/portal/surveys");
        }
        catch (BusinessException ex)
        {
            ModelState.AddModelError(string.Empty, ex.MessageKey);
            return View("~/Views/Portal/Survey.cshtml", new SurveyFormViewModel
            {
                CareId = careId,
                CsatScore = model.CsatScore,
                NpsScore = model.NpsScore,
                Comment = model.Comment,
                Survey = pending
            });
        }
    }

    [HttpGet("/portal/chat")]
    public async Task<IActionResult> Chat(CancellationToken ct)
    {
        if (User.GetCustomerID() is not { } customerId)
        {
            return Forbid();
        }

        var model = new PortalChatViewModel();

        try
        {
            model = await chat.GetPortalChatAsync(customerId, ct);
        }
        catch (BusinessException ex)
        {
            logger.LogWarning(ex, "The portal chat could not be loaded for customer {CustomerID}.", customerId);
            model = new PortalChatViewModel { ErrorKey = ex.MessageKey };
        }

        if (TempData["ChatDraft"] is string draft)
        {
            model = model with { Draft = draft };
        }

        return View("~/Views/Portal/Chat.cshtml", model);
    }

    /// <summary>Polling endpoint of the portal chat: only the messages newer than the last one shown.</summary>
    [HttpGet("/portal/chat/messages")]
    [Produces("application/json")]
    public async Task<IActionResult> ChatMessages(long afterId, CancellationToken ct)
    {
        if (User.GetCustomerID() is not { } customerId)
        {
            return Forbid();
        }

        try
        {
            var result = await chat.GetPortalPollAsync(customerId, afterId, ct);

            return Json(new
            {
                lastId = result.LastMessageId,
                messages = result.Messages.Select(m => new
                {
                    id = m.MessageId,
                    body = m.Body,
                    mine = m.IsMine,
                    senderName = m.SenderName,
                    timeText = m.TimeText
                }),
                statusKey = result.StatusKey,
                statusText = localizer[result.StatusKey].Value
            });
        }
        catch (BusinessException ex)
        {
            logger.LogWarning(ex, "Polling the portal chat failed for customer {CustomerID}.", customerId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { errorKey = ex.MessageKey });
        }
    }

    [HttpPost("/portal/chat/send")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendChat(string? body, CancellationToken ct)
    {
        if (User.GetCustomerID() is not { } customerId)
        {
            return Forbid();
        }

        try
        {
            await chat.SendCustomerAsync(customerId, body, ct);
        }
        catch (BusinessException ex)
        {
            TempData["MessageKey"] = ex.MessageKey;
            TempData["MessageOk"] = false;
            TempData["ChatDraft"] = body;
        }

        return Redirect("/portal/chat");
    }

    [HttpGet("/portal/profile")]
    public async Task<IActionResult> Profile(CancellationToken ct) => await ProfilePageAsync(new ChangePasswordViewModel(), ct);
    [HttpPost("/portal/profile/password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model, CancellationToken ct)
    {
        if (User.GetAccountID() is not { } accountId)
        {
            return Forbid();
        }

        if (!ModelState.IsValid)
        {
            return await ProfilePageAsync(model, ct);
        }

        try
        {
            await portal.ChangePasswordAsync(accountId, model, ct);
            TempData["MessageKey"] = "Profile_PasswordChanged";
            TempData["MessageOk"] = true;
            return Redirect("/portal/profile");
        }
        catch (BusinessException ex)
        {
            // A wrong current password belongs next to its field, not at the top of the page.
            ModelState.AddModelError(
                ex.MessageKey == "Error_CurrentPasswordWrong" ? nameof(model.CurrentPassword) : string.Empty,
                ex.MessageKey);
            return await ProfilePageAsync(model, ct);
        }
    }

    private async Task<IActionResult> ProfilePageAsync(ChangePasswordViewModel password, CancellationToken ct)
    {
        if (User.GetCustomerID() is not { } customerId)
        {
            return Forbid();
        }

        var model = new PortalProfileViewModel { Password = password };

        try
        {
            var profile = await portal.GetProfileAsync(customerId, ct);
            model = new PortalProfileViewModel
            {
                Profile = profile,
                Password = password,
                ErrorKey = profile is null ? "Error_Unexpected" : null
            };
        }
        catch (BusinessException ex)
        {
            logger.LogWarning(ex, "The portal profile could not be loaded for customer {CustomerID}.", customerId);
            model = new PortalProfileViewModel { Password = password, ErrorKey = ex.MessageKey };
        }

        return View("~/Views/Portal/Profile.cshtml", model);
    }

    private async Task<PortalRequestFormViewModel> BuildRequestFormAsync(
        int customerId, CancellationToken ct, PortalRequestFormViewModel? form = null)
    {
        form ??= new PortalRequestFormViewModel();
        return new PortalRequestFormViewModel
        {
            ServiceTypeId = form.ServiceTypeId,
            Title = form.Title,
            Content = form.Content,
            Priority = form.Priority,
            ContractId = form.ContractId,
            ServiceTypes = await portal.GetServiceTypesAsync(ct),
            Contracts = await portal.GetContractsAsync(customerId, ct),
        };
    }

    private async Task<PortalFeedbackFormViewModel> BuildFeedbackFormAsync(
        int customerId, CancellationToken ct, PortalFeedbackFormViewModel? form = null)
    {
        form ??= new PortalFeedbackFormViewModel();
        return new PortalFeedbackFormViewModel
        {
            FeedbackType = form.FeedbackType,
            Content = form.Content,
            Priority = form.Priority,
            ServiceRequestId = form.ServiceRequestId,
            Requests = await portal.GetRequestsAsync(customerId, ct),
        };
    }

    /// <summary>Null when the file is acceptable, otherwise the resource key of the message to show.</summary>
    private static string? ValidateProof(IFormFile? proof, out string extension)
    {
        extension = string.Empty;

        if (proof is null || proof.Length == 0)
        {
            return "Validation_PortalProofRequired";
        }

        extension = Path.GetExtension(proof.FileName).ToLowerInvariant();
        if (!ProofExtensions.Contains(extension))
        {
            return "Validation_PortalProofType";
        }

        return proof.Length > ProofMaxBytes ? "Validation_PortalProofTooLarge" : null;
    }
}
