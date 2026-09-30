using GreenLand.Application.Common.HealthChecks;
using GreenLand.Application.Features.Inventory.Expiry;
using MediatR;

namespace GreenLand.API.Services;

/// <summary>
/// Sweeps stock lots for approaching and passed expiry dates, emitting the events spec §18.2, §36 and
/// §42 all ask for.
///
/// Expiry was previously only a report somebody had to remember to open, which is the wrong shape for
/// the problem: stock expires whether or not anyone ran the report that week, and by the time a
/// review notices, the window in which the goods could still have been used, transferred or returned
/// has usually closed.
///
/// Hourly rather than by the minute. Expiry is measured in days, so the sweep only has to be
/// reliable enough to catch the day a lot crosses a threshold -- checking more often would cost a
/// query an hour to learn nothing.
/// </summary>
public sealed class StockExpiryHostedService(
    IServiceScopeFactory scopeFactory,
    IWorkflowHeartbeat heartbeat,
    ILogger<StockExpiryHostedService> logger) : BackgroundService
{
    // The cadence lives on the health check (HIS-165), so the two cannot drift apart.
    private static readonly TimeSpan PollInterval = StockExpiryHeartbeatHealthCheck.Interval;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PollInterval);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                    break;

                using var scope = scopeFactory.CreateScope();
                var sender = scope.ServiceProvider.GetRequiredService<ISender>();
                var result = await sender.Send(new SweepStockExpiryCommand(), stoppingToken);

                if (result.IsSuccess)
                    heartbeat.RecordSuccess(StockExpiryHeartbeatHealthCheck.JobName);

                if (result.IsSuccess && result.Value > 0)
                    logger.LogInformation("Raised {Count} stock expiry event(s).", result.Value);

                // The minimum-shelf-life sweep rides the same tick (HIS-218): it answers a different
                // question -- is this batch still pickable -- but from the same two facts, the batch and the
                // clock, at the same day granularity. A second hosted service would duplicate this loop, its
                // scope and its schedule to no purpose.
                //
                // Its own try/catch, and it does NOT touch the heartbeat. The heartbeat names the expiry job
                // and its health check owns that cadence (HIS-165); letting a shelf-life failure clear or
                // suppress that signal would make one sweep lie about the other.
                try
                {
                    var shelfLife = await sender.Send(new SweepMinimumShelfLifeCommand(), stoppingToken);

                    if (shelfLife.IsSuccess && shelfLife.Value > 0)
                    {
                        logger.LogInformation(
                            "Raised {Count} minimum-shelf-life violation event(s).", shelfLife.Value);
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception exception)
                {
                    logger.LogError(exception, "Minimum shelf life sweep failed.");
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Stock expiry sweep failed.");
            }
        }
    }
}
