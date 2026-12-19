using FlooringManager.Application.Photos;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FlooringManager.Infrastructure.Photos;

/// <summary>
/// Hourly cleanup of uploads that were started but never completed (ADR-010). On a
/// free host that sleeps when idle this simply runs whenever the API is awake, which
/// is enough: a stale Pending row is invisible to users, only wasted storage.
/// </summary>
public sealed class PendingPhotoSweeper(
    IServiceScopeFactory scopes,
    TimeProvider timeProvider,
    ILogger<PendingPhotoSweeper> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, timeProvider);

        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                var removed = await scope.ServiceProvider
                    .GetRequiredService<IJobPhotoService>()
                    .SweepStalePendingAsync(stoppingToken);

                if (removed > 0) logger.LogInformation("Removed {Count} stale pending photo uploads", removed);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Pending photo sweep failed; will retry next interval");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
