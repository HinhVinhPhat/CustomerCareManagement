using System.ComponentModel.DataAnnotations;
using CcmWeb.Helpers;

namespace CcmWeb.Models.ViewModels;

/// <summary>One row of <c>/admin/care-rules</c>: a rule that turns an event into a planned task.</summary>
public sealed record CareRuleRow(
    int RuleId,
    string RuleName,
    string CareType,
    string TriggerEvent,
    int OffsetDays,
    string? TierFilter,
    bool IsActive);

/// <summary>One row of the "how long a tier may go without care" table.</summary>
public sealed record CarePolicyRow(string Tier, int MaxDaysWithoutCare);

/// <summary>One row of the feedback SLA table.</summary>
public sealed record SlaPolicyRow(byte Priority, int FirstResponseHours, int ResolveHours);

/// <summary>The whole configuration screen: the three tables plus the active care type catalogue.</summary>
public sealed class CareConfigViewModel
{
    public IReadOnlyList<CareRuleRow> Rules { get; init; } = [];

    public IReadOnlyList<CarePolicyRow> Policies { get; init; } = [];

    public IReadOnlyList<SlaPolicyRow> Slas { get; init; } = [];

    /// <summary>Only active types; a rule may not point at a locked type.</summary>
    public IReadOnlyList<CareTypeOption> CareTypes { get; init; } = [];

    public string? ErrorKey { get; init; }

    /// <summary>
    /// The rule the user just submitted and that failed validation, so the dialog can reopen with the
    /// typed values instead of losing them. Null on a normal page load.
    /// </summary>
    public CareRuleFormViewModel? RuleForm { get; init; }

    /// <summary>True when <see cref="RuleForm"/> came back from a failed create/update.</summary>
    public bool OpenRuleDialog { get; init; }

    /// <summary>Field name (RuleName, OffsetDays...) to the resource key of its message.</summary>
    public IReadOnlyDictionary<string, string> RuleErrors { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);
}

/// <summary>
/// The add/edit form of a care rule. The rules mirror <c>CHK_CareRule_Event</c>,
/// <c>CHK_CareRule_Tier</c> and <c>CHK_CareRule_Offset</c>; the database refuses anything else too.
/// </summary>
public sealed class CareRuleFormViewModel : IValidatableObject
{
    public int RuleId { get; set; }

    [Required(ErrorMessage = "Validation_CareRuleNameRequired")]
    [StringLength(100, ErrorMessage = "Validation_CareRuleNameTooLong")]
    [Display(Name = "CareRule_Name")]
    public string RuleName { get; init; } = string.Empty;

    [Required(ErrorMessage = "Validation_CareRuleTypeRequired")]
    [Display(Name = "Care_Type")]
    public string? CareType { get; init; }

    [Required(ErrorMessage = "Validation_CareRuleEventRequired")]
    [Display(Name = "CareRule_Event")]
    public string? TriggerEvent { get; init; }

    [Display(Name = "CareRule_Offset")]
    public int OffsetDays { get; init; }

    [Display(Name = "CareRule_TierFilter")]
    public string? TierFilter { get; init; }

    [Display(Name = "Payment_State")]
    public bool IsActive { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (TriggerEvent is not null && !WorkConstants.CareRuleEvents.All.Contains(TriggerEvent))
        {
            yield return new ValidationResult("Validation_CareRuleEventInvalid", [nameof(TriggerEvent)]);
        }

        if (TierFilter is not null && !WorkConstants.CustomerTiers.All.Contains(TierFilter))
        {
            yield return new ValidationResult("Validation_CareRuleTierInvalid", [nameof(TierFilter)]);
        }

        // The sign of the offset follows the event; a wrong sign would schedule the task on the
        // wrong side of the event (for example after a contract already expired).
        if (TriggerEvent is not null)
        {
            var (min, max) = OffsetRange(TriggerEvent);
            if (OffsetDays < min || OffsetDays > max)
            {
                yield return new ValidationResult(
                    "Validation_CareRuleOffsetInvalid", [nameof(OffsetDays)]);
            }
        }
    }

    /// <summary>The range <c>CHK_CareRule_Offset</c> allows for this event.</summary>
    public static (int Min, int Max) OffsetRange(string triggerEvent) => triggerEvent switch
    {
        WorkConstants.CareRuleEvents.ContractExpiring => (-365, 0),
        WorkConstants.CareRuleEvents.Birthday => (-30, 30),
        WorkConstants.CareRuleEvents.NoRecentCare => (0, 0),
        _ => (0, 365),
    };
}

/// <summary>One editable row of the tier care interval.</summary>
public sealed class CarePolicyItem
{
    [Required]
    public string Tier { get; init; } = string.Empty;

    [Range(7, 730, ErrorMessage = "Validation_CarePolicyDaysInvalid")]
    public int MaxDaysWithoutCare { get; init; }
}

public sealed class CarePolicyFormViewModel
{
    public List<CarePolicyItem> Items { get; init; } = [];
}

/// <summary>One editable row of the feedback SLA table.</summary>
public sealed class SlaPolicyItem
{
    [Range(1, 3, ErrorMessage = "Validation_SlaPriorityInvalid")]
    public byte Priority { get; init; }

    [Range(1, 720, ErrorMessage = "Validation_SlaHoursInvalid")]
    public int FirstResponseHours { get; init; }

    [Range(1, 720, ErrorMessage = "Validation_SlaHoursInvalid")]
    public int ResolveHours { get; init; }
}

public sealed class SlaPolicyFormViewModel
{
    public List<SlaPolicyItem> Items { get; init; } = [];
}
