using CcmWeb.Models.ViewModels;

namespace CcmWeb.Services;

/// <summary>Result of a portal sign-in attempt on <c>CUSTOMER_ACCOUNT</c>.</summary>
public enum CustomerLoginResult
{
    Success,
    InvalidCredentials,
    Locked,
    NotApproved,
}

/// <summary>The portal customer once the password matched.</summary>
public sealed record AuthenticatedCustomer(
    int CustomerAccountId,
    int CustomerId,
    string Username,
    string FullName);

public sealed record CustomerLoginOutcome(CustomerLoginResult Result, AuthenticatedCustomer? Customer);

/// <summary>The customer side of the portal (M09): sign-in and the read-only pages of the menu.</summary>
public interface ICustomerPortalService
{
    Task<CustomerLoginOutcome> AuthenticateAsync(string username, string password);

    Task<PortalOverview> GetOverviewAsync(int customerId, CancellationToken ct = default);

    /// <summary>Việc khách nên xem ngay: hợp đồng chờ xác nhận và hóa đơn sắp đến hạn (M10).</summary>
    Task<IReadOnlyList<PortalTodoItem>> GetTodoAsync(int customerId, CancellationToken ct = default);

    Task<IReadOnlyList<PortalContractRow>> GetContractsAsync(int customerId, CancellationToken ct = default);

    Task<IReadOnlyList<PortalRequestRow>> GetRequestsAsync(int customerId, CancellationToken ct = default);

    Task<IReadOnlyList<PortalFeedbackRow>> GetFeedbacksAsync(int customerId, CancellationToken ct = default);

    /// <summary>Các lần chăm sóc của đúng khách này, mới nhất trước; không có ghi chú nội bộ.</summary>
    Task<IReadOnlyList<PortalCareRow>> GetCaresAsync(int customerId, CancellationToken ct = default);

    /// <summary>Null when the customer has no portal account row; the caller shows a generic error.</summary>
    Task<PortalProfile?> GetProfileAsync(int customerId, CancellationToken ct = default);

    /// <summary>The contract detail, or null when the id belongs to another customer or does not exist.</summary>
    Task<ContractDetailViewModel?> GetContractDetailAsync(
        int customerId, int contractId, CancellationToken ct = default);

    /// <summary>Accept (true) or reject (false) a Sent contract; the procedure re-checks the ownership.</summary>
    Task RespondAsync(int customerId, int contractId, bool accept, string? reason, CancellationToken ct = default);

    /// <summary>Submit a transfer proof for the open invoice of the customer's own contract.</summary>
    Task SubmitPaymentAsync(
        int customerId, int contractId, string proofFilePath, string proofFileName,
        CancellationToken ct = default);

    Task<IReadOnlyList<ServiceTypeOption>> GetServiceTypesAsync(CancellationToken ct = default);

    Task CreateRequestAsync(int customerId, PortalRequestFormViewModel form, CancellationToken ct = default);

    Task CancelRequestAsync(int customerId, int requestId, CancellationToken ct = default);

    /// <summary>Null when the request belongs to another customer or does not exist.</summary>
    Task<PortalRequestDetail?> GetRequestAsync(int customerId, int requestId, CancellationToken ct = default);

    Task CreateFeedbackAsync(int customerId, PortalFeedbackFormViewModel form, CancellationToken ct = default);

    Task ChangePasswordAsync(int customerAccountId, ChangePasswordViewModel form, CancellationToken ct = default);
}
