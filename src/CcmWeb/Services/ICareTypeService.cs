using CcmWeb.Models.ViewModels;

namespace CcmWeb.Services;

/// <summary>
/// The <c>CARE_TYPE</c> catalogue: the Manager keeps it on <c>/admin/care-types</c>, and the care
/// screens read it so a type added there can be chosen straight away.
/// </summary>
public interface ICareTypeService
{
    /// <summary>Active types in display order; what the care form and the filter offer.</summary>
    Task<IReadOnlyList<CareTypeOption>> GetActiveOptionsAsync(CancellationToken ct = default);

    /// <summary>Every type with its usage count, for the administration screen.</summary>
    Task<IReadOnlyList<CareTypeRow>> GetAllAsync(CancellationToken ct = default);

    Task<CareTypeFormViewModel?> GetAsync(int careTypeId, CancellationToken ct = default);

    Task<int> CreateAsync(CareTypeFormViewModel form, CancellationToken ct = default);

    Task UpdateAsync(int careTypeId, CareTypeFormViewModel form, CancellationToken ct = default);

    Task SetActiveAsync(int careTypeId, bool isActive, CancellationToken ct = default);

    /// <summary>The row for a type name, or null; the care service needs its score rule.</summary>
    Task<CareTypeOption?> FindActiveAsync(string typeName, CancellationToken ct = default);
}
