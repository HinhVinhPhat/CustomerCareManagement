using CcmWeb.Models.ViewModels;

namespace CcmWeb.Services;

/// <summary>
/// The Manager screen that keeps the care rule engine configurable (<c>/admin/care-rules</c>):
/// <c>CARE_RULE</c>, <c>CARE_POLICY</c> and <c>SLA_POLICY</c> from file 07, plus a manual run of
/// <c>sp_RunCareJobs</c> so a change takes effect without waiting for the daily job.
/// </summary>
public interface ICareConfigService
{
    Task<CareConfigViewModel> GetAsync(CancellationToken ct = default);

    Task<int> CreateRuleAsync(CareRuleFormViewModel form, CancellationToken ct = default);

    Task UpdateRuleAsync(int ruleId, CareRuleFormViewModel form, CancellationToken ct = default);

    Task SetRuleActiveAsync(int ruleId, bool active, CancellationToken ct = default);

    Task UpdatePoliciesAsync(CarePolicyFormViewModel form, CancellationToken ct = default);

    Task UpdateSlasAsync(SlaPolicyFormViewModel form, CancellationToken ct = default);

    /// <summary>Generates the tasks, escalates feedback and records today's score snapshot.</summary>
    Task RunJobsAsync(CancellationToken ct = default);
}
