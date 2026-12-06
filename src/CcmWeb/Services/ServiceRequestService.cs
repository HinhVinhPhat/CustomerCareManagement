using CcmWeb.Helpers;
using CcmWeb.Models.EF;
using CcmWeb.Models.ViewModels;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CcmWeb.Services;

/// <summary>
/// Danh sách và chi tiết yêu cầu dịch vụ. Trạng thái, ngày hoàn tất và ràng buộc phân công đều do
/// hai thủ tục của CSDL quyết định; service chỉ gọi và dịch lỗi thành thông điệp nghiệp vụ.
/// </summary>
public sealed class ServiceRequestService(ApplicationDbContext db, ILogger<ServiceRequestService> logger)
    : IServiceRequestService
{
    public async Task<ServiceRequestSearchResult> SearchAsync(
        ServiceRequestFilter filter, CancellationToken ct = default)
    {
        var query = db.VwServiceRequestInfos.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            var q = filter.Q.Trim();
            query = query.Where(v => v.Title.Contains(q) || v.CustomerName.Contains(q));
        }

        if (filter.Status is not null)
        {
            query = query.Where(v => v.Status == filter.Status);
        }

        if (filter.Priority is { } priority)
        {
            query = query.Where(v => v.Priority == priority);
        }

        if (filter.ServiceTypeId is { } typeId)
        {
            query = query.Where(v => v.ServiceTypeId == typeId);
        }

        if (filter.EmployeeId is { } employeeId)
        {
            query = query.Where(v => v.AssignedEmployeeId == employeeId);
        }

        query = (filter.Sort, filter.Desc) switch
        {
            (ServiceRequestFilter.SortByCreatedTime, false) => query
                .OrderBy(v => v.CreatedTime).ThenBy(v => v.Priority),
            (ServiceRequestFilter.SortByCreatedTime, true) => query
                .OrderByDescending(v => v.CreatedTime).ThenBy(v => v.Priority),
            (ServiceRequestFilter.SortByCustomer, false) => query
                .OrderBy(v => v.CustomerName).ThenBy(v => v.Priority)
                .ThenByDescending(v => v.CreatedTime),
            (ServiceRequestFilter.SortByCustomer, true) => query
                .OrderByDescending(v => v.CustomerName).ThenBy(v => v.Priority)
                .ThenByDescending(v => v.CreatedTime),
            (_, true) => query
                .OrderByDescending(v => v.Priority).ThenByDescending(v => v.CreatedTime),
            _ => query
                .OrderBy(v => v.Priority).ThenByDescending(v => v.CreatedTime),
        };

        var totalRows = await query.CountAsync(ct);

        var rows = await query
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(v => new ServiceRequestRow(
                v.RequestId,
                v.CustomerId,
                v.CustomerName,
                v.ServiceTypeId,
                v.TypeName,
                v.ContractId,
                v.Title,
                v.Priority,
                v.Status,
                v.AssignedEmployeeId,
                v.AssigneeName,
                v.CreatedTime))
            .ToListAsync(ct);

        return new ServiceRequestSearchResult(rows, totalRows);
    }

    public async Task<ServiceRequestDetailViewModel?> GetDetailAsync(
        int requestId, CancellationToken ct = default)
    {
        var view = await db.VwServiceRequestInfos
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.RequestId == requestId, ct);

        if (view is null)
        {
            return null;
        }

        var customer = await db.Customers
            .AsNoTracking()
            .Where(c => c.CustomerId == view.CustomerId)
            .Select(c => new { c.Phone, c.Email })
            .FirstOrDefaultAsync(ct);

        return new ServiceRequestDetailViewModel
        {
            RequestId = view.RequestId,
            CustomerId = view.CustomerId,
            CustomerName = view.CustomerName,
            CustomerPhone = customer?.Phone,
            CustomerEmail = customer?.Email,
            ContractId = view.ContractId,
            TypeName = view.TypeName,
            Title = view.Title,
            Content = view.Content,
            Priority = view.Priority,
            Status = view.Status,
            CreatedTime = view.CreatedTime,
            CompletedDate = view.CompletedDate,
            AssignedEmployeeId = view.AssignedEmployeeId,
            AssigneeName = view.AssigneeName,
            Response = view.Response,
            Staff = await GetStaffAsync(ct)
        };
    }

    public async Task AssignAsync(int requestId, int employeeId, CancellationToken ct = default)
    {
        if (employeeId <= 0)
        {
            throw new BusinessException("Error_EmployeeInvalid");
        }

        try
        {
            await db.Database.ExecuteSqlRawAsync(
                "EXEC dbo.sp_AssignServiceRequest @RequestID = {0}, @EmployeeID = {1}",
                [requestId, employeeId],
                ct);
        }
        catch (SqlException ex)
        {
            logger.LogWarning(ex, "sp_AssignServiceRequest failed for request {RequestID}.", requestId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task UpdateStatusAsync(
        int requestId, string status, string? response, CancellationToken ct = default)
    {
        if (!WorkConstants.ServiceRequestStatus.All.Contains(status))
        {
            throw new BusinessException("Error_ServiceRequestStatusInvalid");
        }

        var trimmed = string.IsNullOrWhiteSpace(response) ? null : response.Trim();

        if (trimmed is { Length: > ServiceRequestRules.MaxResponseLength })
        {
            throw new BusinessException("Validation_ServiceRequestResponseTooLong");
        }

        try
        {
            // NULL phải là tham số có kiểu, EF không ánh xạ được DBNull không kiểu; thủ tục giữ
            // phản hồi cũ khi nhận NULL.
            var responseParameter = new SqlParameter(
                "@Response", System.Data.SqlDbType.NVarChar, ServiceRequestRules.MaxResponseLength)
            {
                Value = (object?)trimmed ?? DBNull.Value
            };

            await db.Database.ExecuteSqlRawAsync(
                "EXEC dbo.sp_UpdateServiceRequestStatus @RequestID = @RequestID, @Status = @Status, @Response = @Response",
                [
                    new SqlParameter("@RequestID", requestId),
                    new SqlParameter("@Status", status),
                    responseParameter
                ],
                ct);
        }
        catch (SqlException ex)
        {
            logger.LogWarning(ex, "sp_UpdateServiceRequestStatus failed for request {RequestID}.", requestId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task<IReadOnlyList<EmployeeOption>> GetStaffAsync(CancellationToken ct = default) =>
        await LookupQueries.StaffAsync(db, ct);

    public async Task<IReadOnlyList<ServiceTypeOption>> GetServiceTypesAsync(
        CancellationToken ct = default) =>
        await db.ServiceTypes
            .AsNoTracking()
            .Where(t => t.IsActive)
            .OrderBy(t => t.SortOrder)
            .ThenBy(t => t.TypeName)
            .Select(t => new ServiceTypeOption(t.ServiceTypeId, t.TypeName))
            .ToListAsync(ct);
}

/// <summary>Giới hạn dài của cột <c>SERVICE_REQUEST.Response</c> (<c>NVARCHAR(1000)</c>).</summary>
internal static class ServiceRequestRules
{
    public const int MaxResponseLength = 1000;
}
