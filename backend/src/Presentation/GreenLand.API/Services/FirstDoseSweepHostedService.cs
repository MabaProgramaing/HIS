using GreenLand.Application.Common.HealthChecks;
using GreenLand.Application.Features.Pharmacy.Doses;
using MediatR;

namespace GreenLand.API.Services;

/// <summary>
/// Advances the first-dose records and escalates the late ones on a schedule (spec §12; HIS-120).
///
/// <para>
/// <b>A sweep, because the case this exists for produces no event.</b> HIS-094's dose reconciliation
/// is woken by <c>MedicationAdministrationRecordedDomainEvent</c>, which only fires when a nurse
/// records an outcome. A first dose that is verified, dispensed and then simply never given raises
/// nothing at all — so the only way to notice it is to go and look.
/// </para>
///
/// <para>
/// Five minutes, matching <see cref="ReservationExpiryHostedService"/>: the shortest first-dose SLA
/// is measured in tens of minutes, so this is comfortably inside it while staying far cheaper than a
/// per-minute sweep. The work itself is an idempotent command, which is what makes it testable
/// without starting a host and safe to run twice.
/// </para>
/// </summary>
public sealed class FirstDoseSweepHostedService(
    IServiceScopeFactory scopeFactory,
    IWorkflowHeartbeat heartbeat,
    ILogger<FirstDoseSweepHostedService> logger) : BackgroundService
{
    // The cadence lives on the health check (HIS-165), so the two cannot drift apart.
    private static readonly TimeSpan PollInterval = FirstDoseSweepHeartbeatHealthCheck.Interval;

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
                var result = await sender.Send(new SweepFirstDosesCommand(), stoppingToken);

                if (result.IsSuccess)
                    heartbeat.RecordSuccess(FirstDoseSweepHeartbeatHealthCheck.JobName);

                if (result.IsSuccess && result.Value.Escalated > 0)
                {
                    logger.LogWarning(
                        "First-dose sweep escalated {Escalated} overdue order(s) of {Evaluated} open.",
                        result.Value.Escalated,
                        result.Value.Evaluated);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "First-dose sweep failed.");
            }
        }
    }
}
