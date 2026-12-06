using CcmWeb.Models.EF;
using Microsoft.EntityFrameworkCore;

namespace CcmWeb.Services;

/// <summary>Shape of the one row <c>sp_RunChatJobs</c> returns.</summary>
public sealed class ChatJobResult
{
    public int EscalatedLevel1 { get; set; }

    public int EscalatedLevel2 { get; set; }

    public int AutoClosed { get; set; }
}

/// <summary>
/// The database has no SQL Agent, so the chat job runs from the web application (M12). Every 15
/// minutes: escalate the conversations nobody answered and close the ones idle for 14 days. A daily
/// run would let a 4-hour SLA be missed for 20 hours, which is why this service is not folded into
/// <see cref="ContractExpiryService"/>.
/// </summary>
public sealed class ChatJobService(
    IServiceScopeFactory scopeFactory,
    ILogger<ChatJobService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);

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

            var result = await db.Database
                .SqlQueryRaw<ChatJobResult>("EXEC dbo.sp_RunChatJobs")
                .ToListAsync(cancellationToken);

            var row = result.FirstOrDefault();

            if (row is not null && (row.EscalatedLevel1 + row.EscalatedLevel2 + row.AutoClosed) > 0)
            {
                logger.LogInformation(
                    "Chat job finished: {Level1} conversation(s) escalated to level 1, {Level2} to level 2, {Closed} closed.",
                    row.EscalatedLevel1, row.EscalatedLevel2, row.AutoClosed);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A failure here must not stop the web application.
            logger.LogError(ex, "The chat job failed.");
        }
    }
}
