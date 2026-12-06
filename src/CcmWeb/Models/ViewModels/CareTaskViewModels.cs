using System.ComponentModel.DataAnnotations;
using System.Globalization;
using CcmWeb.Helpers;

namespace CcmWeb.Models.ViewModels;

/// <summary>One open care task (<c>vw_MyCareTasks</c>), the row the "my tasks" tab shows.</summary>
public sealed record CareTaskRow(
    int CareId,
    int CustomerId,
    string CustomerName,
    string? Phone,
    string Tier,
    int? AssignedEmployeeId,
    string AssignedName,
    string CareType,
    string? Content,
    DateOnly? ScheduledDate,
    int? DaysUntilDue,
    string ScheduleStatus,
    int? ContractId,
    int? FeedbackId,
    int? ContactPersonId,
    string? ContactPersonName,
    int? RuleId,
    string? RuleName)
{
    public bool IsOverdue => ScheduleStatus == WorkConstants.ScheduleStatus.Overdue;
}

/// <summary>The "my tasks" tab, grouped the same way as the schedule.</summary>
public sealed class CareMyTasksViewModel
{
    public IReadOnlyList<CareTaskRow> Rows { get; init; } = [];

    public bool ShowAll { get; init; }

    public IReadOnlyList<CareTaskRow> Overdue =>
        Rows.Where(r => r.ScheduleStatus == WorkConstants.ScheduleStatus.Overdue).ToList();

    public IReadOnlyList<CareTaskRow> Today =>
        Rows.Where(r => r.ScheduleStatus == WorkConstants.ScheduleStatus.Today).ToList();

    public IReadOnlyList<CareTaskRow> Upcoming =>
        Rows.Where(r => r.ScheduleStatus == WorkConstants.ScheduleStatus.Upcoming).ToList();

    public IReadOnlyList<CareTaskRow> Later =>
        Rows.Where(r => r.ScheduleStatus == WorkConstants.ScheduleStatus.Later).ToList();

    public int Total => Rows.Count;

    public int OverdueCount => Overdue.Count;
}

/// <summary>
/// The form that plans a care task (<c>sp_AddCareTask</c>). The assignment defaults to the signed-in
/// employee; a Manager may choose somebody else.
/// </summary>
public sealed class CareTaskFormViewModel : IValidatableObject
{
    [Required(ErrorMessage = "Validation_CareCustomerRequired")]
    [Display(Name = "Common_Customer")]
    public int? CustomerId { get; set; }

    [Required(ErrorMessage = "Validation_CareTypeRequired")]
    [Display(Name = "Care_Type")]
    public string? CareType { get; set; }

    [Required(ErrorMessage = "Validation_CareTaskAssigneeRequired")]
    [Display(Name = "Care_Task_Assignee")]
    public int? AssignedEmployeeId { get; set; }

    [Required(ErrorMessage = "Validation_CareTaskDateRequired")]
    [Display(Name = "Care_Task_ScheduledDate")]
    [DataType(DataType.Date)]
    public DateOnly? ScheduledDate { get; set; }

    [StringLength(CareRules.MaxContentLength, ErrorMessage = "Validation_ContentTooLong")]
    [Display(Name = "Common_Content")]
    public string? Content { get; set; }

    [Display(Name = "Care_Task_Contract")]
    public int? ContractId { get; set; }

    [Display(Name = "Care_Task_Feedback")]
    public int? FeedbackId { get; set; }

    [Display(Name = "Care_Task_ContactPerson")]
    public int? ContactPersonId { get; set; }

    public DateOnly Today { get; init; } = DateOnly.FromDateTime(DateTime.Today);

    public string? ReturnUrl { get; set; }

    public IReadOnlyList<CustomerOption> Customers { get; set; } = [];

    public IReadOnlyList<CareTypeOption> CareTypes { get; set; } = [];

    public IReadOnlyList<EmployeeOption> Staff { get; set; } = [];

    /// <summary>The contact persons of the chosen customer, when one was picked.</summary>
    public IReadOnlyList<ContactPersonRow> ContactPeople { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (CareTypes.Count > 0 && CareType is not null
            && CareTypes.All(t => t.Name != CareType))
        {
            yield return new ValidationResult(
                "Validation_CareTypeInvalid", [nameof(CareType)]);
        }

        if (ScheduledDate is { } date && date < Today)
        {
            yield return new ValidationResult(
                "Error_DateInPast", [nameof(ScheduledDate)]);
        }

        if (ContactPersonId is not null && CustomerId is null)
        {
            yield return new ValidationResult(
                "Error_ContactPersonInvalid", [nameof(ContactPersonId)]);
        }
    }
}

/// <summary>Finish a planned task; optionally plans the next one in the same transaction.</summary>
public sealed class CareCompleteFormViewModel : IValidatableObject
{
    public int CareId { get; set; }

    /// <summary>The employee finishing the task, taken from the signed-in claim.</summary>
    public int EmployeeId { get; set; }

    [Required(ErrorMessage = "Validation_CareResultRequired")]
    [StringLength(CareRules.MaxResultLength, ErrorMessage = "Validation_ResultTooLong")]
    [Display(Name = "Common_Result")]
    public string? Result { get; set; }

    [StringLength(CareRules.MaxContentLength, ErrorMessage = "Validation_ContentTooLong")]
    [Display(Name = "Common_Content")]
    public string? Content { get; set; }

    [Range(1, 5, ErrorMessage = "Validation_SurveyScoreInvalid")]
    [Display(Name = "Care_Score")]
    public byte? SatisfactionScore { get; set; }

    [Display(Name = "Care_NextAppointment")]
    [DataType(DataType.Date)]
    public DateOnly? NextScheduledDate { get; set; }

    [Display(Name = "Care_Type")]
    public string? NextCareType { get; set; }

    /// <summary>The task being finished, so the dialog can show who and when.</summary>
    public CareTaskRow? Task { get; init; }

    public IReadOnlyList<CareTypeOption> CareTypes { get; set; } = [];

    public string? ReturnUrl { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (NextScheduledDate is { } date && date < DateOnly.FromDateTime(DateTime.Today))
        {
            yield return new ValidationResult(
                "Error_DateInPast", [nameof(NextScheduledDate)]);
        }

        if (NextScheduledDate is not null && string.IsNullOrWhiteSpace(NextCareType))
        {
            yield return new ValidationResult(
                "Validation_CareTypeRequired", [nameof(NextCareType)]);
        }

        if (SatisfactionScore is not null && CareTypes.Count > 0 && Task is not null
            && CareTypes.FirstOrDefault(t => t.Name == Task.CareType) is { RequiresSurvey: false })
        {
            yield return new ValidationResult(
                "Validation_SurveyScoreInvalid", [nameof(SatisfactionScore)]);
        }
    }
}

/// <summary>Move a planned task to another date / assignee (<c>sp_RescheduleCare</c>).</summary>
public sealed class CareRescheduleFormViewModel
{
    public int CareId { get; set; }

    [Required(ErrorMessage = "Validation_CareTaskDateRequired")]
    [Display(Name = "Care_Task_ScheduledDate")]
    [DataType(DataType.Date)]
    public DateOnly? ScheduledDate { get; set; }

    [Display(Name = "Care_Task_Assignee")]
    public int? AssignedEmployeeId { get; set; }

    public CareTaskRow? Task { get; init; }

    public IReadOnlyList<EmployeeOption> Staff { get; set; } = [];
}

/// <summary>Cancel a planned task; the reason is required (<c>sp_CancelCare</c>).</summary>
public sealed class CareCancelFormViewModel
{
    public int CareId { get; set; }

    [Required(ErrorMessage = "Validation_ReasonRequired")]
    [StringLength(300, ErrorMessage = "Validation_ContentTooLong")]
    [Display(Name = "Care_CancelReason")]
    public string? Reason { get; set; }

    public CareTaskRow? Task { get; init; }
}

/// <summary>One neglected customer (<c>vw_NeglectedCustomers</c>).</summary>
public sealed record NeglectedCustomerRow(
    int CustomerId,
    string CustomerName,
    string? Phone,
    string Tier,
    string? OwnerName,
    DateOnly? LastCareDate,
    int? DaysSinceCare,
    int MaxDaysWithoutCare,
    int? DaysOverLimit);

/// <summary>One customer health row (<c>vw_CustomerHealthTrend</c>, file 08 adds the trend).</summary>
public sealed record CustomerHealthRow(
    int CustomerId,
    string CustomerName,
    string Tier,
    string? OwnerName,
    int RecencyPart,
    int? SatisfactionPart,
    int? FeedbackPart,
    int ContractPart,
    int? HealthScore,
    string HealthStatus,
    int? ScoreChange,
    DateOnly? PreviousSnapshotDate);

/// <summary>The /care/insights page: customers past their care interval and the health scores.</summary>
public sealed class CareInsightsViewModel
{
    public IReadOnlyList<NeglectedCustomerRow> Neglected { get; init; } = [];

    public IReadOnlyList<CustomerHealthRow> Health { get; init; } = [];

    public string? ErrorKey { get; init; }

    public bool HasNeglected => Neglected.Count > 0;
}

/// <summary>One unanswered survey of the signed-in customer (<c>vw_PendingSurvey</c>).</summary>
public sealed record PendingSurveyRow(
    int CareId,
    string CareType,
    DateOnly? EventDate,
    string? EmployeeName);

/// <summary>One answer the customer already gave.</summary>
public sealed record SurveyAnswerRow(
    int SurveyId,
    byte CsatScore,
    byte? NpsScore,
    string? Comment,
    string Channel,
    DateTime SubmittedTime,
    string? CareType);

/// <summary>Answer a survey on the portal (<c>sp_SubmitSurvey</c>).</summary>
public sealed class SurveyFormViewModel : IValidatableObject
{
    public int CareId { get; set; }

    [Required(ErrorMessage = "Validation_SurveyCsatRequired")]
    [Range(1, 5, ErrorMessage = "Validation_SurveyScoreInvalid")]
    [Display(Name = "Survey_Csat")]
    public byte? CsatScore { get; set; }

    [Range(0, 10, ErrorMessage = "Validation_SurveyNpsInvalid")]
    [Display(Name = "Survey_Nps")]
    public byte? NpsScore { get; set; }

    [StringLength(500, ErrorMessage = "Validation_ContentTooLong")]
    [Display(Name = "Survey_Comment")]
    public string? Comment { get; set; }

    public PendingSurveyRow? Survey { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (CsatScore is null)
        {
            yield return new ValidationResult(
                "Validation_SurveyCsatRequired", [nameof(CsatScore)]);
        }
    }
}

/// <summary>The portal survey page: what is waiting and what was already answered.</summary>
public sealed class PortalSurveysViewModel
{
    public IReadOnlyList<PendingSurveyRow> Pending { get; init; } = [];

    public IReadOnlyList<SurveyAnswerRow> Answers { get; init; } = [];

    /// <summary>Set when the page could not be read; a failed query is not an empty list.</summary>
    public string? ErrorKey { get; init; }
}

/// <summary>One contact person of a customer (<c>CUSTOMER_CONTACT_PERSON</c>).</summary>
public sealed record ContactPersonRow(
    int ContactPersonId,
    string FullName,
    string? Position,
    string Role,
    string? Email,
    string? Phone,
    bool IsPrimary,
    bool IsActive);

/// <summary>Add or edit a contact person of a customer.</summary>
public sealed class ContactPersonFormViewModel
{
    public int CustomerId { get; set; }

    public int? ContactPersonId { get; set; }

    [Required(ErrorMessage = "Validation_ContactPersonNameRequired")]
    [StringLength(100, ErrorMessage = "Validation_ContentTooLong")]
    [Display(Name = "ContactPerson_Name")]
    public string? FullName { get; set; }

    [StringLength(100, ErrorMessage = "Validation_ContentTooLong")]
    [Display(Name = "ContactPerson_Position")]
    public string? Position { get; set; }

    [Required(ErrorMessage = "Validation_ContactPersonRoleRequired")]
    [Display(Name = "ContactPerson_Role")]
    public string? Role { get; set; }

    [EmailAddress(ErrorMessage = "Validation_EmailInvalid")]
    [StringLength(100, ErrorMessage = "Validation_ContentTooLong")]
    [Display(Name = "Customer_Field_Email")]
    public string? Email { get; set; }

    [StringLength(15, ErrorMessage = "Validation_ContentTooLong")]
    [Display(Name = "Customer_Field_Phone")]
    public string? Phone { get; set; }

    [Display(Name = "ContactPerson_IsPrimary")]
    public bool IsPrimary { get; set; }

    public string? CustomerName { get; set; }

    public IReadOnlyList<string> RoleOptions { get; init; } = ContactPersonRoles.All;
}

/// <summary>Values of <c>CUSTOMER_CONTACT_PERSON.Role</c> (<c>CHK_ContactPerson_Role</c>).</summary>
public static class ContactPersonRoles
{
    public const string Decision = "Decision";
    public const string Technical = "Technical";
    public const string Accounting = "Accounting";
    public const string Other = "Other";

    public static readonly string[] All = [Decision, Technical, Accounting, Other];
}

/// <summary>One row of a feedback's status history (<c>FEEDBACK_HISTORY</c>).</summary>
public sealed record FeedbackHistoryRow(
    DateTime ChangedTime,
    string? OldStatus,
    string NewStatus,
    string? OldEmployeeName,
    string? NewEmployeeName,
    string? ChangedByName,
    string? Note);

/// <summary>The SLA facts of one feedback (<c>vw_FeedbackSla</c>).</summary>
public sealed record FeedbackSlaRow(
    DateOnly? DueDate,
    int? HoursUntilDue,
    bool IsOverdue,
    DateTime? FirstResponseDueTime,
    DateTime? FirstResponseTime,
    bool FirstResponseBreached,
    byte EscalationLevel);

/// <summary>One row of the care KPI report (<c>sp_CareKpiReport</c>).</summary>
public sealed record CareKpiRow(
    int Month,
    int TasksPlanned,
    int DoneOnTime,
    int DoneLate,
    int StillOverdue,
    int Cancelled,
    decimal? CareOnTimeRate,
    int SurveyAnswers,
    decimal? AvgCsat,
    decimal? Nps,
    int FeedbackReceived,
    int FeedbackResolved,
    decimal? AvgResolveDays,
    decimal? SlaOnTimeRate,
    int ContractsRenewed,
    int ContractsExpired,
    decimal? RenewalRate);

/// <summary>The care dashboard block (<c>sp_CareDashboard</c>).</summary>
public sealed record CareDashboardRow(
    int OverdueTasks,
    int TodayTasks,
    int Next7DaysTasks,
    int NeglectedCustomers,
    int AtRiskCustomers,
    int FeedbackBreachingSla,
    decimal? AvgCsat90Days,
    decimal? Nps90Days);

/// <summary>The task page: what is planned, and the three actions that may follow.</summary>
public sealed class CareTaskDetailsViewModel
{
    public CareTaskRow Task { get; init; } = null!;

    /// <summary>
    /// True only when the task's care type requires a survey: the database rejects a satisfaction
    /// score on any other type (error 50040), so the score field must not be shown for them.
    /// </summary>
    public bool RequiresSurvey { get; init; }

    public CareCompleteFormViewModel Complete { get; init; } = new();

    public CareRescheduleFormViewModel Reschedule { get; init; } = new();

    public CareCancelFormViewModel Cancel { get; init; } = new();
}