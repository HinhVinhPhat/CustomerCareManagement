using CcmWeb.Helpers;
using CcmWeb.Models.ViewModels;
using CcmWeb.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CcmWeb.Controllers;

/// <summary>
/// Yêu cầu dịch vụ của khách, dành cho nhân viên (m10-service-requests-portal-ux). Cả ba vai trò
/// đều xem và xử lý được (GRANT của role_Sales/role_Support trong file 02); khách đăng nhập bị chặn
/// và chuyển về /portal. Phân công và trạng thái chỉ đi qua hai thủ tục của CSDL.
/// </summary>
[Authorize(Roles = $"{WorkConstants.Roles.Manager},{WorkConstants.Roles.Sales},{WorkConstants.Roles.Support}")]
public class ServiceRequestsController(
    IServiceRequestService serviceRequests,
    ISettingService settings,
    ILogger<ServiceRequestsController> logger) : Controller
{
    [HttpGet("/service-requests")]
    public async Task<IActionResult> Index(
        string? q,
        string? status,
        byte? priority,
        int? typeId,
        int? employeeId,
        string? sort = null,
        bool desc = false,
        int? page = null,
        int? pageSize = null,
        CancellationToken ct = default)
    {
        var filter = new ServiceRequestFilter
        {
            Q = string.IsNullOrWhiteSpace(q) ? null : q.Trim(),
            Status = WorkConstants.ServiceRequestStatus.All.Contains(status ?? string.Empty) ? status : null,
            Priority = priority is { } p && WorkConstants.FeedbackPriorities.All.Contains(p) ? p : null,
            ServiceTypeId = typeId is > 0 ? typeId : null,
            EmployeeId = employeeId is > 0 ? employeeId : null,
            Sort = Utils.SanitiseSort(sort, ServiceRequestFilter.SortFields, ServiceRequestFilter.SortByPriority),
            Desc = desc,
            Page = Utils.SanitisePage(page),
            PageSize = pageSize is null
                ? await settings.GetPageSizeAsync(ct)
                : Utils.SanitisePageSize(pageSize)
        };

        try
        {
            var result = await serviceRequests.SearchAsync(filter, ct);

            return View(new ServiceRequestListViewModel
            {
                Filter = filter,
                Rows = result.Rows,
                TotalRows = result.TotalRows,
                Staff = await serviceRequests.GetStaffAsync(ct),
                ServiceTypes = await serviceRequests.GetServiceTypesAsync(ct)
            });
        }
        catch (BusinessException ex)
        {
            logger.LogWarning(ex, "The service request list could not be loaded.");

            return View(new ServiceRequestListViewModel { Filter = filter, ErrorKey = ex.MessageKey });
        }
    }

    [HttpGet("/service-requests/{id:int}")]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var model = await serviceRequests.GetDetailAsync(id, ct);

        return model is null ? NotFound() : View(model);
    }

    [HttpPost("/service-requests/{id:int}/assign")]
    public async Task<IActionResult> Assign(int id, int employeeId, CancellationToken ct)
    {
        try
        {
            await serviceRequests.AssignAsync(id, employeeId, ct);
            logger.LogInformation(
                "Employee {EmployeeID} assigned service request {RequestID} to {Assignee}.",
                User.GetEmployeeID(), id, employeeId);

            TempData["MessageKey"] = "ServiceRequest_Assigned";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            logger.LogWarning(ex, "Assigning service request {RequestID} failed.", id);
            TempData["MessageKey"] = ex.MessageKey;
            TempData["MessageOk"] = false;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("/service-requests/{id:int}/status")]
    public async Task<IActionResult> UpdateStatus(
        int id, string? status, string? response, CancellationToken ct)
    {
        try
        {
            await serviceRequests.UpdateStatusAsync(id, status ?? string.Empty, response, ct);
            logger.LogInformation(
                "Employee {EmployeeID} changed service request {RequestID} to {Status}.",
                User.GetEmployeeID(), id, status);

            TempData["MessageKey"] = "ServiceRequest_StatusUpdated";
            TempData["MessageOk"] = true;
        }
        catch (BusinessException ex)
        {
            logger.LogWarning(ex, "Changing service request {RequestID} failed.", id);
            TempData["MessageKey"] = ex.MessageKey;
            TempData["MessageOk"] = false;
        }

        return RedirectToAction(nameof(Details), new { id });
    }
}
