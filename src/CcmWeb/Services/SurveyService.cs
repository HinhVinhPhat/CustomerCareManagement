using CcmWeb.Helpers;
using CcmWeb.Models.EF;
using CcmWeb.Models.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace CcmWeb.Services;

/// <summary>
/// Customer surveys (file 07). The portal reads <c>vw_PendingSurvey</c> for what is still waiting and
/// writes answers through <c>sp_SubmitSurvey</c>; a low CSAT score opens a complaint through the
/// trigger, so the application never creates that feedback itself.
/// </summary>
public interface ISurveyService
{
    Task<PortalSurveysViewModel> GetForCustomerAsync(int customerId, CancellationToken ct = default);

    Task<PendingSurveyRow?> GetPendingAsync(
        int customerId, int careId, CancellationToken ct = default);

    Task SubmitAsync(int customerId, SurveyFormViewModel form, CancellationToken ct = default);

    /// <summary>Surveys waiting for the customer, for the portal bell.</summary>
    Task<int> CountPendingAsync(int customerId, CancellationToken ct = default);
}

public sealed class SurveyService(ApplicationDbContext db, ILogger<SurveyService> logger) : ISurveyService
{
    public async Task<PortalSurveysViewModel> GetForCustomerAsync(
        int customerId, CancellationToken ct = default)
    {
        var pending = await db.VwPendingSurveys
            .AsNoTracking()
            .Where(v => v.CustomerId == customerId)
            .OrderByDescending(v => v.EventDate)
            .Select(v => new PendingSurveyRow(v.CareId, v.CareType, v.EventDate, v.EmployeeName))
            .ToListAsync(ct);

        var answers = await db.CustomerSurveys
            .AsNoTracking()
            .Where(s => s.CustomerId == customerId)
            .OrderByDescending(s => s.SubmittedTime)
            .Select(s => new SurveyAnswerRow(
                s.SurveyId,
                s.CsatScore,
                s.NpsScore,
                s.Comment,
                s.Channel,
                s.SubmittedTime,
                s.Care != null ? s.Care.CareType : null))
            .ToListAsync(ct);

        return new PortalSurveysViewModel { Pending = pending, Answers = answers };
    }

    public async Task<PendingSurveyRow?> GetPendingAsync(
        int customerId, int careId, CancellationToken ct = default) =>
        await db.VwPendingSurveys
            .AsNoTracking()
            .Where(v => v.CustomerId == customerId && v.CareId == careId)
            .Select(v => new PendingSurveyRow(v.CareId, v.CareType, v.EventDate, v.EmployeeName))
            .FirstOrDefaultAsync(ct);

    public async Task SubmitAsync(
        int customerId, SurveyFormViewModel form, CancellationToken ct = default)
    {
        try
        {
            await db.Database.ExecuteSqlRawAsync(
                "EXEC dbo.sp_SubmitSurvey @CustomerID = {0}, @CsatScore = {1}, @NpsScore = {2}, " +
                "@Comment = {3}, @CareID = {4}, @Channel = N'Portal'",
                [
                    customerId,
                    form.CsatScore!.Value,
                    (object?)form.NpsScore ?? DBNull.Value,
                    (object?)Trimmed(form.Comment) ?? DBNull.Value,
                    form.CareId
                ],
                ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Submitting a survey for care task {CareID} failed.", form.CareId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public Task<int> CountPendingAsync(int customerId, CancellationToken ct = default) =>
        db.VwPendingSurveys.AsNoTracking().CountAsync(v => v.CustomerId == customerId, ct);

    private static string? Trimmed(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
