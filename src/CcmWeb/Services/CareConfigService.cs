using CcmWeb.Helpers;
using CcmWeb.Models.EF;
using CcmWeb.Models.Entities;
using CcmWeb.Models.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace CcmWeb.Services;

/// <summary>
/// Reads and writes the three configuration tables. The tables have no trigger, so EF is safe here;
/// the CHECK constraints are repeated as view-model validation to give a field message instead of a
/// raw SQL error. Changing a value never rewrites tasks that already exist.
/// </summary>
public sealed class CareConfigService(
    ApplicationDbContext db,
    ILogger<CareConfigService> logger) : ICareConfigService
{
    public async Task<CareConfigViewModel> GetAsync(CancellationToken ct = default)
    {
        var rules = await db.CareRules.AsNoTracking()
            .OrderBy(r => r.RuleId)
            .Select(r => new CareRuleRow(
                r.RuleId, r.RuleName, r.CareType, r.TriggerEvent, r.OffsetDays, r.TierFilter, r.IsActive))
            .ToListAsync(ct);

        var policies = await db.CarePolicies.AsNoTracking()
            .OrderBy(p => p.MaxDaysWithoutCare)
            .Select(p => new CarePolicyRow(p.Tier, p.MaxDaysWithoutCare))
            .ToListAsync(ct);

        var slas = await db.SlaPolicies.AsNoTracking()
            .OrderBy(s => s.Priority)
            .Select(s => new SlaPolicyRow(s.Priority, s.FirstResponseHours, s.ResolveHours))
            .ToListAsync(ct);

        var careTypes = await db.CareTypes.AsNoTracking()
            .Where(t => t.IsActive)
            .OrderBy(t => t.SortOrder)
            .ThenBy(t => t.TypeName)
            .Select(t => new CareTypeOption(t.TypeName, t.RequiresSurvey))
            .ToListAsync(ct);

        return new CareConfigViewModel
        {
            Rules = rules,
            Policies = policies,
            Slas = slas,
            CareTypes = careTypes,
        };
    }

    public async Task<int> CreateRuleAsync(CareRuleFormViewModel form, CancellationToken ct = default)
    {
        await EnsureCareTypeAsync(form.CareType, ct);

        var rule = new CareRule
        {
            RuleName = form.RuleName.Trim(),
            CareType = form.CareType!,
            TriggerEvent = form.TriggerEvent!,
            OffsetDays = form.OffsetDays,
            TierFilter = NormaliseTier(form.TierFilter),
            IsActive = form.IsActive,
        };

        db.CareRules.Add(rule);
        await SaveAsync("creating a care rule", ct);
        return rule.RuleId;
    }

    public async Task UpdateRuleAsync(
        int ruleId, CareRuleFormViewModel form, CancellationToken ct = default)
    {
        await EnsureCareTypeAsync(form.CareType, ct);

        var rule = await db.CareRules.FirstOrDefaultAsync(r => r.RuleId == ruleId, ct)
            ?? throw new BusinessException("Error_CareRuleNotFound");

        rule.RuleName = form.RuleName.Trim();
        rule.CareType = form.CareType!;
        rule.TriggerEvent = form.TriggerEvent!;
        rule.OffsetDays = form.OffsetDays;
        rule.TierFilter = NormaliseTier(form.TierFilter);
        rule.IsActive = form.IsActive;

        await SaveAsync("updating a care rule", ct);
    }

    public async Task SetRuleActiveAsync(int ruleId, bool active, CancellationToken ct = default)
    {
        var rule = await db.CareRules.FirstOrDefaultAsync(r => r.RuleId == ruleId, ct)
            ?? throw new BusinessException("Error_CareRuleNotFound");

        rule.IsActive = active;
        await SaveAsync("toggling a care rule", ct);
    }

    public async Task UpdatePoliciesAsync(CarePolicyFormViewModel form, CancellationToken ct = default)
    {
        var rows = await db.CarePolicies.ToDictionaryAsync(p => p.Tier, ct);

        // Only the four tiers the table knows; a hidden field cannot invent a new one.
        if (form.Items.Count != rows.Count
            || form.Items.Select(i => i.Tier).Distinct().Count() != rows.Count
            || form.Items.Any(i => !rows.ContainsKey(i.Tier)))
        {
            throw new BusinessException("Validation_CarePolicyTierInvalid");
        }

        foreach (var item in form.Items)
        {
            if (item.MaxDaysWithoutCare is < 7 or > 730)
            {
                throw new BusinessException("Validation_CarePolicyDaysInvalid");
            }

            rows[item.Tier].MaxDaysWithoutCare = item.MaxDaysWithoutCare;
        }

        await SaveAsync("updating the tier care intervals", ct);
    }

    public async Task UpdateSlasAsync(SlaPolicyFormViewModel form, CancellationToken ct = default)
    {
        var rows = await db.SlaPolicies.ToDictionaryAsync(s => s.Priority, ct);

        if (form.Items.Count != rows.Count
            || form.Items.Select(i => i.Priority).Distinct().Count() != rows.Count
            || form.Items.Any(i => !rows.ContainsKey(i.Priority)))
        {
            throw new BusinessException("Validation_SlaPriorityInvalid");
        }

        foreach (var item in form.Items)
        {
            if (item.FirstResponseHours <= 0 || item.ResolveHours < item.FirstResponseHours)
            {
                throw new BusinessException("Validation_SlaHoursInvalid");
            }

            rows[item.Priority].FirstResponseHours = item.FirstResponseHours;
            rows[item.Priority].ResolveHours = item.ResolveHours;
        }

        await SaveAsync("updating the feedback SLA", ct);
    }

    public async Task RunJobsAsync(CancellationToken ct = default)
    {
        try
        {
            await db.Database.ExecuteSqlRawAsync("EXEC dbo.sp_RunCareJobs", ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Running the care jobs by hand failed.");
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    private async Task EnsureCareTypeAsync(string? careType, CancellationToken ct)
    {
        if (careType is null
            || !await db.CareTypes.AnyAsync(t => t.TypeName == careType && t.IsActive, ct))
        {
            throw new BusinessException("Validation_CareTypeInvalid");
        }
    }

    private static string? NormaliseTier(string? tier) =>
        string.IsNullOrWhiteSpace(tier) ? null : tier.Trim();

    private async Task SaveAsync(string action, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "Saving the care configuration failed while {Action}.", action);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }
}
