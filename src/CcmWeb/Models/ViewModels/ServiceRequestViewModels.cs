using System.Globalization;
using CcmWeb.Helpers;

namespace CcmWeb.Models.ViewModels;

/// <summary>Một dòng của danh sách yêu cầu dịch vụ (<c>vw_ServiceRequestInfo</c>).</summary>
public sealed record ServiceRequestRow(
    int RequestId,
    int CustomerId,
    string CustomerName,
    int ServiceTypeId,
    string TypeName,
    int? ContractId,
    string Title,
    byte Priority,
    string Status,
    int? AssignedEmployeeId,
    string? AssigneeName,
    DateTime CreatedTime);

/// <summary>
/// Bộ lọc danh sách yêu cầu dịch vụ. Mọi giá trị đọc từ query string và ghi lại vào link sắp xếp /
/// phân trang, nên danh sách đã lọc là một địa chỉ chép sang tab khác được (design.md 3.4).
/// </summary>
public sealed class ServiceRequestFilter
{
    public const string SortByPriority = "Priority";
    public const string SortByCreatedTime = "CreatedTime";
    public const string SortByCustomer = "Customer";

    public static readonly string[] SortFields =
        [SortByPriority, SortByCreatedTime, SortByCustomer];

    public string? Q { get; init; }

    /// <summary>Một giá trị của <c>CHK_ServiceRequest_Status</c>; null = mọi trạng thái.</summary>
    public string? Status { get; init; }

    public byte? Priority { get; init; }

    public int? ServiceTypeId { get; init; }

    /// <summary>Người phụ trách; chỉ nhận khi là một nhân viên có thật.</summary>
    public int? EmployeeId { get; init; }

    public string Sort { get; init; } = SortByPriority;
    public bool Desc { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = WorkConstants.Settings.DefaultPageSize;

    public bool HasFilters =>
        !string.IsNullOrWhiteSpace(Q) || Status is not null || Priority is not null
        || ServiceTypeId is not null || EmployeeId is not null;

    public string SortQuery(string field) =>
        Build(field, Sort == field && !Desc, 1, PageSize);

    public string PageQuery(int page) => Build(Sort, Desc, page, PageSize);

    public string PageSizeQuery(int size) => Build(Sort, Desc, 1, size);

    private string Build(string sort, bool desc, int page, int pageSize)
    {
        var parameters = new List<string>();

        if (!string.IsNullOrWhiteSpace(Q))
        {
            parameters.Add($"q={Uri.EscapeDataString(Q)}");
        }

        if (Status is not null)
        {
            parameters.Add($"status={Uri.EscapeDataString(Status)}");
        }

        if (Priority is { } priority)
        {
            parameters.Add($"priority={priority.ToString(CultureInfo.InvariantCulture)}");
        }

        if (ServiceTypeId is { } typeId)
        {
            parameters.Add($"typeId={typeId.ToString(CultureInfo.InvariantCulture)}");
        }

        if (EmployeeId is { } employeeId)
        {
            parameters.Add($"employeeId={employeeId.ToString(CultureInfo.InvariantCulture)}");
        }

        if (sort != SortByPriority)
        {
            parameters.Add($"sort={Uri.EscapeDataString(sort)}");
        }

        if (desc)
        {
            parameters.Add("desc=true");
        }

        if (page > 1)
        {
            parameters.Add($"page={page.ToString(CultureInfo.InvariantCulture)}");
        }

        if (pageSize != WorkConstants.Settings.DefaultPageSize)
        {
            parameters.Add($"pageSize={pageSize.ToString(CultureInfo.InvariantCulture)}");
        }

        return parameters.Count == 0 ? string.Empty : $"?{string.Join('&', parameters)}";
    }
}

/// <summary>Trang danh sách yêu cầu dịch vụ: bộ lọc, các dòng và dữ liệu cho thanh phân trang.</summary>
public sealed class ServiceRequestListViewModel
{
    public required ServiceRequestFilter Filter { get; init; }

    public IReadOnlyList<ServiceRequestRow> Rows { get; init; } = [];

    public IReadOnlyList<EmployeeOption> Staff { get; init; } = [];

    public IReadOnlyList<ServiceTypeOption> ServiceTypes { get; init; } = [];

    public string? ErrorKey { get; init; }

    public int TotalRows { get; init; }

    public int TotalPages => TotalRows == 0 ? 0 : (int)Math.Ceiling(TotalRows / (double)Filter.PageSize);

    public int FirstRowNumber => TotalRows == 0 ? 0 : ((Filter.Page - 1) * Filter.PageSize) + 1;

    public int LastRowNumber => Math.Min(Filter.Page * Filter.PageSize, TotalRows);

    public bool HasPreviousPage => Filter.Page > 1 && TotalPages > 0;

    public bool HasNextPage => Filter.Page < TotalPages;

    public IReadOnlyList<int> PageNumbers
    {
        get
        {
            if (TotalPages <= 1)
            {
                return [];
            }

            var start = Math.Max(1, Filter.Page - 2);
            var end = Math.Min(TotalPages, start + 4);
            start = Math.Max(1, end - 4);

            return Enumerable.Range(start, end - start + 1).ToList();
        }
    }
}

/// <summary>
/// Chi tiết một yêu cầu dịch vụ. Trạng thái và ngày hoàn tất do DB quyết định; người phụ trách đổi
/// qua <c>sp_AssignServiceRequest</c>, trạng thái + phản hồi qua <c>sp_UpdateServiceRequestStatus</c>.
/// </summary>
public sealed class ServiceRequestDetailViewModel
{
    public int RequestId { get; init; }

    public int CustomerId { get; init; }

    public string CustomerName { get; init; } = string.Empty;

    public string? CustomerPhone { get; init; }

    public string? CustomerEmail { get; init; }

    public int? ContractId { get; init; }

    public string TypeName { get; init; } = string.Empty;

    public string Title { get; init; } = string.Empty;

    public string? Content { get; init; }

    public byte Priority { get; init; }

    public string Status { get; init; } = string.Empty;

    public DateTime CreatedTime { get; init; }

    public DateOnly? CompletedDate { get; init; }

    public int? AssignedEmployeeId { get; init; }

    public string? AssigneeName { get; init; }

    public string? Response { get; init; }

    public IReadOnlyList<EmployeeOption> Staff { get; init; } = [];

    /// <summary>Yêu cầu đã phân công chưa: DB chặn InProgress/Completed khi còn trống (50024).</summary>
    public bool HasAssignee => AssignedEmployeeId is not null;

    /// <summary>Yêu cầu đã kết thúc thì không phân công hay đổi trạng thái nữa.</summary>
    public bool IsClosed =>
        Status is WorkConstants.ServiceRequestStatus.Completed or WorkConstants.ServiceRequestStatus.Cancelled;
}
