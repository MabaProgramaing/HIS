using GreenLand.Application.Common.HealthChecks;
using GreenLand.Application.Features.Emr.Appointments.Reminders;
using MediatR;

namespace GreenLand.API.Services;

/// <summary>
/// Sends appointment confirmations and reminders as they fall due (see <c>ReminderPlanner</c>). Five minutes
/// is fine-grained enough for reminders measured in hours, and a missed pass only delays a message, since
/// the sweep works from what is due rather than from a timer per appointment.
/// </summary>
public sealed class AppointmentReminderHostedService(
    IServiceScopeFactory scopeFactory,
    IWorkflowHeartbeat heartbeat,
    ILogger<AppointmentReminderHostedService> logger) : BackgroundService
{
    // The cadence lives on the health check (HIS-165), so the check cannot end up judging this sweep
    // against an interval the sweep no longer keeps.
    private static readonly TimeSpan PollInterval = AppointmentReminderHeartbeatHealthCheck.Interval;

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
                var result = await sender.Send(new SendDueAppointmentRemindersCommand(), stoppingToken);

                if (result.IsSuccess)
                    heartbeat.RecordSuccess(AppointmentReminderHeartbeatHealthCheck.JobName);

                if (result.IsSuccess && result.Value > 0)
                    logger.LogInformation("Sent {Count} appointment reminder message(s).", result.Value);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Appointment reminder sweep failed.");
            }
        }
    }
}
