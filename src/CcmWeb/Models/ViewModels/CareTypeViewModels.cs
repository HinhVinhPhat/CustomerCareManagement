using System.ComponentModel.DataAnnotations;

namespace CcmWeb.Models.ViewModels;

/// <summary>A care type as the care form and the filter offer it; the score rule comes from the row.</summary>
public sealed record CareTypeOption(string Name, bool RequiresSurvey);

/// <summary>One row of <c>/admin/care-types</c>: the catalogue entry plus how many care records use it.</summary>
public sealed record CareTypeRow(
    int CareTypeId,
    string TypeName,
    bool RequiresSurvey,
    bool IsActive,
    int SortOrder,
    int UsageCount);

/// <summary>The care type catalogue screen (Manager only).</summary>
public sealed class CareTypeListViewModel
{
    public IReadOnlyList<CareTypeRow> Rows { get; init; } = [];
    public string? ErrorKey { get; init; }
}

/// <summary>The add/edit form of a care type; mirrors the <c>CARE_TYPE</c> constraints.</summary>
public sealed class CareTypeFormViewModel
{
    public int CareTypeId { get; init; }

    [Required(ErrorMessage = "Validation_CareTypeNameRequired")]
    [StringLength(80, ErrorMessage = "Validation_CareTypeNameTooLong")]
    [Display(Name = "CareType_Name")]
    public string TypeName { get; init; } = string.Empty;

    [Display(Name = "CareType_RequiresSurvey")]
    public bool RequiresSurvey { get; init; }

    [Range(0, 999, ErrorMessage = "Validation_CareTypeSortInvalid")]
    [Display(Name = "CareType_SortOrder")]
    public int SortOrder { get; init; }
}
