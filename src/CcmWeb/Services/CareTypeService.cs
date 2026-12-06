using CcmWeb.Helpers;
using CcmWeb.Models.EF;
using CcmWeb.Models.Entities;
using CcmWeb.Models.ViewModels;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CcmWeb.Services;

/// <summary>
/// Reads and writes the care type catalogue. A type is never deleted because <c>CARE.CareType</c>
/// keeps a foreign key to the name; a type that is no longer offered is simply locked instead.
/// </summary>
public sealed class CareTypeService(
    ApplicationDbContext db,
    ILogger<CareTypeService> logger) : ICareTypeService
{
    public async Task<IReadOnlyList<CareTypeOption>> GetActiveOptionsAsync(CancellationToken ct = default) =>
        await db.CareTypes.AsNoTracking()
            .Where(t => t.IsActive)
            .OrderBy(t => t.SortOrder)
            .ThenBy(t => t.TypeName)
            .Select(t => new CareTypeOption(t.TypeName, t.RequiresSurvey))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<CareTypeRow>> GetAllAsync(CancellationToken ct = default) =>
        await db.CareTypes.AsNoTracking()
            .OrderBy(t => t.SortOrder)
            .ThenBy(t => t.TypeName)
            .Select(t => new CareTypeRow(
                t.CareTypeId, t.TypeName, t.RequiresSurvey, t.IsActive, t.SortOrder, t.Cares.Count))
            .ToListAsync(ct);

    public async Task<CareTypeFormViewModel?> GetAsync(int careTypeId, CancellationToken ct = default) =>
        await db.CareTypes.AsNoTracking()
            .Where(t => t.CareTypeId == careTypeId)
            .Select(t => new CareTypeFormViewModel
            {
                CareTypeId = t.CareTypeId,
                TypeName = t.TypeName,
                RequiresSurvey = t.RequiresSurvey,
                SortOrder = t.SortOrder,
            })
            .FirstOrDefaultAsync(ct);

    public async Task<CareTypeOption?> FindActiveAsync(string typeName, CancellationToken ct = default) =>
        await db.CareTypes.AsNoTracking()
            .Where(t => t.IsActive && t.TypeName == typeName)
            .Select(t => new CareTypeOption(t.TypeName, t.RequiresSurvey))
            .FirstOrDefaultAsync(ct);

    public async Task<int> CreateAsync(CareTypeFormViewModel form, CancellationToken ct = default)
    {
        var name = form.TypeName.Trim();
        await EnsureNameFreeAsync(name, null, ct);

        var careType = new CareType
        {
            TypeName = name,
            RequiresSurvey = form.RequiresSurvey,
            SortOrder = form.SortOrder,
            IsActive = true,
        };

        db.CareTypes.Add(careType);

        try
        {
            await db.SaveChangesAsync(ct);
            return careType.CareTypeId;
        }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "Creating care type {TypeName} failed.", name);
            throw new BusinessException(TranslateUnique(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task UpdateAsync(int careTypeId, CareTypeFormViewModel form, CancellationToken ct = default)
    {
        var name = form.TypeName.Trim();
        await EnsureNameFreeAsync(name, careTypeId, ct);

        // EF refuses to change a key property (CARE.CareType references the name, so the scaffold made
        // it an alternate key). The rename is therefore a plain parameterised UPDATE; the cascading
        // ON UPDATE foreign key carries the new name to the existing CARE rows in the same statement.
        try
        {
            var updated = await db.CareTypes
                .Where(t => t.CareTypeId == careTypeId)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(t => t.TypeName, name)
                    .SetProperty(t => t.RequiresSurvey, form.RequiresSurvey)
                    .SetProperty(t => t.SortOrder, form.SortOrder), ct);

            if (updated == 0) throw new BusinessException("Error_CareTypeNotFound");
        }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "Updating care type {CareTypeID} failed.", careTypeId);
            throw new BusinessException(TranslateUnique(ex) ?? "Error_Unexpected", inner: ex);
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            logger.LogWarning(ex, "Updating care type {CareTypeID} hit a unique index.", careTypeId);
            throw new BusinessException("Error_CareTypeNameTaken", inner: ex);
        }
    }

    public async Task SetActiveAsync(int careTypeId, bool isActive, CancellationToken ct = default)
    {
        var careType = await db.CareTypes.FirstOrDefaultAsync(t => t.CareTypeId == careTypeId, ct)
            ?? throw new BusinessException("Error_CareTypeNotFound");

        careType.IsActive = isActive;
        await db.SaveChangesAsync(ct);
    }

    private async Task EnsureNameFreeAsync(string name, int? exceptId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new BusinessException("Error_Required");

        var taken = await db.CareTypes.AsNoTracking()
            .AnyAsync(t => t.TypeName == name && t.CareTypeId != exceptId, ct);

        if (taken) throw new BusinessException("Error_CareTypeNameTaken");
    }

    private static string? TranslateUnique(DbUpdateException ex) =>
        ex.InnerException is SqlException { Number: 2601 or 2627 } ? "Error_CareTypeNameTaken" : null;
}
