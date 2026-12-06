using CcmWeb.Models.EF;
using Microsoft.EntityFrameworkCore;

namespace CcmWeb.Services;

/// <summary>
/// File 07 adds the rule engine that turns <c>CARE_RULE</c> / <c>CARE_POLICY</c> into planned tasks
/// and lifts overdue feedback along its SLA. SQL Server has no Agent here, so the application runs
/// <c>sp_RunCareJobs</c> once at start-up and then once a day.
/// </summary>
public sealed class CareJobService(
    IServiceScopeFactory scopeFactory,
    ILogger<CareJobService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);

        do
        {
            await RunAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            // Two result sets: generated tasks per rule, then the escalation counts.
            await db.Database.ExecuteSqlRawAsync("EXEC dbo.sp_RunCareJobs", cancellationToken);
        }
        catch (Exception ex)
        {
            // A failure here must not stop the web application.
            logger.LogError(ex, "The care job failed");
        }
    }
}
