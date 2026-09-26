using GreenLand.Application.Common.HealthChecks;
using GreenLand.Application.Features.Inventory.Reservations;
using MediatR;

namespace GreenLand.API.Services;

/// <summary>
/// Releases lapsed stock reservations on a schedule (spec §25.3). Stock held by an expired claim is
/// stock nobody can use and nobody is watching, so it has to be reclaimed without waiting for someone
/// to notice — the on-demand command exists for that case, this is the one that keeps the warehouse
/// honest between times. Five minutes is well inside the granularity anyone sets an expiry at, while
/// staying far cheaper than the per-minute sweep a reservation-heavy warehouse would not thank us for.
/// </summary>
public sealed class ReservationExpiryHostedService(
    IServiceScopeFactory scopeFactory,
    IWorkflowHeartbeat heartbeat,
    ILogger<ReservationExpiryHostedService> logger) : BackgroundService
{
    // The cadence lives on the health check (HIS-165), so the check cannot end up judging this sweep
    // against an interval the sweep no longer keeps.
    private static readonly TimeSpan PollInterval = ReservationExpiryHeartbeatHealthCheck.Interval;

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
                var result = await sender.Send(new ExpireStaleReservationsCommand(), stoppingToken);

                if (result.IsSuccess)
                    heartbeat.RecordSuccess(ReservationExpiryHeartbeatHealthCheck.JobName);

                if (result.IsSuccess && result.Value > 0)
                    logger.LogInformation("Released {Count} expired stock reservation(s).", result.Value);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Reservation expiry sweep failed.");
            }
        }
    }
}
