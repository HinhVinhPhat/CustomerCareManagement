using CcmWeb.Models.ViewModels;

namespace CcmWeb.Services;

/// <summary>Một trang của danh sách yêu cầu dịch vụ kèm tổng số dòng trước khi phân trang.</summary>
public sealed record ServiceRequestSearchResult(IReadOnlyList<ServiceRequestRow> Rows, int TotalRows);

/// <summary>
/// Trang yêu cầu dịch vụ của nhân viên. Đọc từ <c>vw_ServiceRequestInfo</c>; phân công đi qua
/// <c>sp_AssignServiceRequest</c>, trạng thái + phản hồi qua <c>sp_UpdateServiceRequestStatus</c>.
/// Ngày hoàn tất và ràng buộc "phải phân công trước khi xử lý" do CSDL giữ, service không tính lại.
/// </summary>
public interface IServiceRequestService
{
    Task<ServiceRequestSearchResult> SearchAsync(
        ServiceRequestFilter filter, CancellationToken ct = default);

    Task<ServiceRequestDetailViewModel?> GetDetailAsync(
        int requestId, CancellationToken ct = default);

    Task AssignAsync(int requestId, int employeeId, CancellationToken ct = default);

    Task UpdateStatusAsync(
        int requestId, string status, string? response, CancellationToken ct = default);

    Task<IReadOnlyList<EmployeeOption>> GetStaffAsync(CancellationToken ct = default);

    Task<IReadOnlyList<ServiceTypeOption>> GetServiceTypesAsync(CancellationToken ct = default);
}
