using CcmWeb.Helpers;
using CcmWeb.Models.ViewModels;
using CcmWeb.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace CcmWeb.Controllers;

/// <summary>
/// The staff side of the chat (M12). A thin controller: the claims decide who is asking, the service
/// decides what may be read, and the database decides what may be written. The inbox is the shared
/// queue - nobody has to be assigned before a customer can be answered.
/// </summary>
[Authorize(Roles = "Manager,Sales,Support")]
public class InboxController(
    IChatService chat,
    IEmployeeService employees,
    IStringLocalizer<SharedResource> localizer,
    ILogger<InboxController> logger) : Controller
{
    [HttpGet("/inbox")]
    public async Task<IActionResult> Index(string? tab, string? q, CancellationToken ct)
    {
        if (User.GetEmployeeID() is not { } employeeId)
        {
            return Forbid();
        }

        try
        {
            return View("~/Views/Inbox/Index.cshtml",
                await chat.GetInboxAsync(employeeId, User.GetRole(), tab ?? string.Empty, q, ct));
        }
        catch (BusinessException ex)
        {
            logger.LogWarning(ex, "The chat inbox could not be loaded for employee {EmployeeID}.", employeeId);
            return View("~/Views/Inbox/Index.cshtml", new InboxViewModel
            {
                Tab = WorkConstants.InboxTabs.Normalise(tab),
                Q = q,
                ErrorKey = ex.MessageKey
            });
        }
    }

    /// <summary>Số việc của hai tab, để trang tự làm mới mà không tải lại cả bảng.</summary>
    [HttpGet("/inbox/summary")]
    [Produces("application/json")]
    public async Task<IActionResult> Summary(CancellationToken ct)
    {
        if (User.GetEmployeeID() is not { } employeeId)
        {
            return Forbid();
        }

        try
        {
            var counts = await chat.GetCountsAsync(employeeId, ct);
            return Json(new { waiting = counts.Waiting, mine = counts.Mine });
        }
        catch (BusinessException ex)
        {
            logger.LogWarning(ex, "The chat counters could not be read for employee {EmployeeID}.", employeeId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { errorKey = ex.MessageKey });
        }
    }

    [HttpGet("/inbox/{id:int}")]
    public async Task<IActionResult> Conversation(int id, CancellationToken ct)
    {
        if (User.GetEmployeeID() is not { } employeeId)
        {
            return Forbid();
        }

        var model = await chat.GetConversationAsync(id, employeeId, User.GetRole(), ct);
        if (model is null)
        {
            // Nobody may read a closed conversation of somebody else, so it looks non-existent.
            return NotFound();
        }

        if (model.CanAssign)
        {
            model = model with { Assignees = await employees.GetStaffAsync(ct) };
        }

        if (TempData["ChatDraft"] is string draft)
        {
            model = model with { Draft = draft };
        }

        return View("~/Views/Inbox/Conversation.cshtml", model);
    }

    /// <summary>Polling endpoint of the open thread: only the messages newer than the last one shown.</summary>
    [HttpGet("/inbox/{id:int}/messages")]
    [Produces("application/json")]
    public async Task<IActionResult> Messages(int id, long afterId, CancellationToken ct)
    {
        if (User.GetEmployeeID() is not { } employeeId)
        {
            return Forbid();
        }

        try
        {
            var result = await chat.GetPollAsync(id, afterId, employeeId, User.GetRole(), ct);

            return result is null
                ? NotFound()
                : Json(new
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
                    statusText = localizer[result.StatusKey].Value,
                    canReply = result.CanReply
                });
        }
        catch (BusinessException ex)
        {
            logger.LogWarning(ex, "Polling conversation {ConversationID} failed.", id);
            return StatusCode(StatusCodes.Status500InternalServerError, new { errorKey = ex.MessageKey });
        }
    }

    [HttpPost("/inbox/{id:int}/send")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Send(int id, string? body, CancellationToken ct)
    {
        if (User.GetEmployeeID() is not { } employeeId)
        {
            return Forbid();
        }

        try
        {
            await chat.SendAsync(id, employeeId, User.GetRole(), body, ct);
        }
        catch (BusinessException ex)
        {
            TempData["MessageKey"] = ex.MessageKey;
            TempData["MessageOk"] = false;
            // The typed text survives the round trip; the user should not lose a long message.
            TempData["ChatDraft"] = body;
        }

        return Redirect($"/inbox/{id}");
    }

    [HttpPost("/inbox/{id:int}/close")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Close(int id, CancellationToken ct)
    {
        if (User.GetEmployeeID() is not { } employeeId)
        {
            return Forbid();
        }

        try
        {
            await chat.CloseAsync(id, employeeId, ct);
            TempData["MessageKey"] = "Chat_Closed";
            TempData["MessageOk"] = true;
            return Redirect("/inbox");
        }
        catch (BusinessException ex)
        {
            TempData["MessageKey"] = ex.MessageKey;
            TempData["MessageOk"] = false;
            return Redirect($"/inbox/{id}");
        }
    }

    [HttpPost("/inbox/{id:int}/assign")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(int id, int employeeId, CancellationToken ct)
    {
        if (User.GetEmployeeID() is not { } actorId)
        {
            return Forbid();
        }

        try
        {
            await chat.AssignAsync(id, employeeId, actorId, ct);
            TempData["MessageKey"] = "Chat_AssignDone";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            TempData["MessageKey"] = ex.MessageKey;
            TempData["MessageOk"] = false;
        }

        return Redirect($"/inbox/{id}");
    }

    /// <summary>A staff member starts the conversation, so care can be proactive, not only reactive.</summary>
    [HttpPost("/inbox/start")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(int customerId, string? body, CancellationToken ct)
    {
        if (User.GetEmployeeID() is not { } employeeId)
        {
            return Forbid();
        }

        try
        {
            var conversationId = await chat.StartConversationAsync(customerId, employeeId, body, ct);
            TempData["MessageKey"] = "Chat_Started";
            TempData["MessageOk"] = true;
            return Redirect($"/inbox/{conversationId}");
        }
        catch (BusinessException ex)
        {
            TempData["MessageKey"] = ex.MessageKey;
            TempData["MessageOk"] = false;
            TempData["ChatDraft"] = body;
            return Redirect("/inbox");
        }
    }
}
