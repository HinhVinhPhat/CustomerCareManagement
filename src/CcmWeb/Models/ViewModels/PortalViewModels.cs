namespace CcmWeb.Models.ViewModels;

using System.ComponentModel.DataAnnotations;

/// <summary>One contract row of the portal (<c>vw_ContractInfo</c>, own contracts only).</summary>
public sealed record PortalContractRow(
    int ContractId,
    DateOnly SignDate,
    DateOnly EndDate,
    decimal TotalValue,
    string Status);

/// <summary>One service request row of the portal (<c>vw_ServiceRequestInfo</c>).</summary>
public sealed record PortalRequestRow(
    int RequestId,
    string TypeName,
    string Title,
    byte Priority,
    string Status,
    DateTime CreatedTime);

/// <summary>One feedback row of the portal (<c>FEEDBACK</c> of the signed-in customer).</summary>
public sealed record PortalFeedbackRow(
    int FeedbackId,
    string FeedbackType,
    string? Content,
    byte Priority,
    string FeedbackStatus,
    DateTime CreatedTime);

/// <summary>One care visit of the signed-in customer; internal notes stay on the staff side.</summary>
public sealed record PortalCareRow(
    int CareId,
    DateOnly? CareDate,
    string CareType,
    string? EmployeeName,
    DateOnly? NextAppointmentDate);

/// <summary>
/// The numbers of the portal overview, computed from the customer's own rows. The last two were added
/// in M10: a contract sent to the customer and a contract waiting for the transfer.
/// </summary>
public sealed record PortalOverview(
    int ActiveContracts,
    decimal EffectiveValue,
    int OpenRequests,
    int OpenFeedbacks,
    int PendingConfirmation,
    int AwaitingPayment);

/// <summary>One line of the portal "To do" block: work the customer should look at now.</summary>
public sealed record PortalTodoItem(string Title, string Detail, string Link);

/// <summary>The read-only profile of the signed-in customer and its portal account.</summary>
public sealed record PortalProfile(
    string CustomerName,
    string CustomerType,
    string Tier,
    string? Email,
    string? Phone,
    string? Address,
    string? WardName,
    string? ProvinceName,
    DateOnly CreatedDate,
    bool IsActive,
    string Username,
    DateTime? LastLoginTime);

/// <summary>The portal home: the overview numbers plus a short look at contracts and requests.</summary>
public sealed class PortalHomeViewModel
{
    public required string CustomerName { get; init; }

    public PortalOverview? Overview { get; init; }

    public IReadOnlyList<PortalContractRow> Contracts { get; init; } = [];

    public IReadOnlyList<PortalRequestRow> Requests { get; init; } = [];

    /// <summary>Hợp đồng chờ xác nhận và hóa đơn sắp đến hạn (M10); rỗng thì view ẩn khối.</summary>
    public IReadOnlyList<PortalTodoItem> Todo { get; init; } = [];

    /// <summary>Set when the page could not be read; a failed query is not an empty list.</summary>
    public string? ErrorKey { get; init; }
}

public sealed class PortalContractsViewModel
{
    public IReadOnlyList<PortalContractRow> Contracts { get; init; } = [];

    public string? ErrorKey { get; init; }
}

public sealed class PortalRequestsViewModel
{
    public IReadOnlyList<PortalRequestRow> Requests { get; init; } = [];

    public string? ErrorKey { get; init; }
}

public sealed class PortalFeedbacksViewModel
{
    public IReadOnlyList<PortalFeedbackRow> Feedbacks { get; init; } = [];

    public string? ErrorKey { get; init; }
}

public sealed class PortalCaresViewModel
{
    public IReadOnlyList<PortalCareRow> Cares { get; init; } = [];

    public string? ErrorKey { get; init; }
}

public sealed class PortalProfileViewModel
{
    public PortalProfile? Profile { get; init; }

    public ChangePasswordViewModel Password { get; init; } = new();

    public string? ErrorKey { get; init; }
}

/// <summary>An active <c>SERVICE_TYPE</c> the customer may request.</summary>
public sealed record ServiceTypeOption(int ServiceTypeId, string TypeName);

/// <summary>The contract detail page of the portal: the staff query plus the payment QR of the day.</summary>
public sealed class PortalContractDetailViewModel
{
    public required ContractDetailViewModel Detail { get; init; }

    public CompanyBankInfo? Bank { get; init; }

    /// <summary>EMVCo string drawn as a QR; null while the invoice is closed or no bank is configured.</summary>
    public string? QrPayload { get; init; }

    /// <summary>The contract waits for the customer's accept/reject decision.</summary>
    public bool CanRespond => Detail.Header.Status == Helpers.WorkConstants.ContractStatus.Sent;

    /// <summary>An open invoice waits for a transfer proof; the customer uploads it from here.</summary>
    public bool CanSubmitPayment =>
        Detail.Header.Status == Helpers.WorkConstants.ContractStatus.AwaitingPayment
        && Detail.Invoice is { Status: Helpers.WorkConstants.InvoiceStatus.Issued };
}

/// <summary>The "send a service request" form of the portal.</summary>
public sealed class PortalRequestFormViewModel
{
    [Display(Name = "Portal_RequestType")]
    public int? ServiceTypeId { get; set; }

    [Display(Name = "Portal_RequestTitle")]
    [Required(ErrorMessage = "Validation_PortalRequestTitleRequired")]
    [StringLength(200, ErrorMessage = "Validation_PortalRequestTitleTooLong")]
    public string Title { get; set; } = string.Empty;

    [Display(Name = "Portal_RequestContent")]
    [StringLength(2000, ErrorMessage = "Validation_PortalRequestContentTooLong")]
    public string? Content { get; set; }

    [Display(Name = "Feedback_Priority")]
    public byte Priority { get; set; } = Helpers.WorkConstants.FeedbackPriorities.Medium;

    [Display(Name = "Portal_RequestContract")]
    public int? ContractId { get; set; }

    public IReadOnlyList<ServiceTypeOption> ServiceTypes { get; init; } = [];

    public IReadOnlyList<PortalContractRow> Contracts { get; init; } = [];
}

/// <summary>One request in full, with the company's answer when it exists.</summary>
public sealed record PortalRequestDetail(
    int RequestId,
    int? ContractId,
    string TypeName,
    string Title,
    string? Content,
    byte Priority,
    string Status,
    DateTime CreatedTime,
    string? Response,
    DateOnly? CompletedDate);

/// <summary>The "send feedback" form of the portal; the request link is optional and must be the customer's.</summary>
public sealed class PortalFeedbackFormViewModel
{
    [Display(Name = "Feedback_Type")]
    [Required(ErrorMessage = "Validation_PortalFeedbackTypeInvalid")]
    public string? FeedbackType { get; set; }

    [Display(Name = "Feedback_Content")]
    [Required(ErrorMessage = "Validation_PortalFeedbackContentRequired")]
    [StringLength(2000, ErrorMessage = "Validation_PortalFeedbackContentTooLong")]
    public string Content { get; set; } = string.Empty;

    [Display(Name = "Feedback_Priority")]
    public byte Priority { get; set; } = Helpers.WorkConstants.FeedbackPriorities.Medium;

    [Display(Name = "Portal_Feedback_RelatedRequest")]
    public int? ServiceRequestId { get; set; }

    /// <summary>The customer's own requests; the list is what makes the optional link selectable.</summary>
    public IReadOnlyList<PortalRequestRow> Requests { get; init; } = [];
}
