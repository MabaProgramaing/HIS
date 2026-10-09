using System.Reflection;
using GreenLand.API.Services;
using GreenLand.Application.Common.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace GreenLand.API.Tests.Middleware;

/// <summary>
/// Every background sweep in this process is accounted for by something that would notice it stopping
/// (HIS-165).
///
/// <para>
/// <b>Why a reflection guard and not three more unit tests.</b> The defect this task fixed was not that a
/// heartbeat was wrong — it was that <b>three of six sweeps never got one</b>, while the other three did, and
/// nothing said so. The three unit-tested sweeps are now correct; a seventh added next month would repeat the
/// whole finding exactly. This is the test that makes the omission loud instead of invisible: a new
/// <c>BackgroundService</c> has to declare which kind of visibility it has, or fail here.
/// </para>
///
/// <para>
/// <b>The two-mechanism fact this guard cannot see.</b> Scheduled work in this process runs on <em>two</em>
/// mechanisms: these <c>BackgroundService</c> pollers, and <b>Hangfire</b> recurring jobs registered in
/// <c>Program.cs</c>, which have their own dashboard at <c>/hangfire</c>, their own storage and their own
/// retry behaviour. This test covers the first only. Anyone reading it should not conclude the sweeps below
/// are all the scheduled work there is.
/// </para>
/// </summary>
public class BackgroundSweepVisibilityTests
{
    /// <summary>
    /// Every <c>BackgroundService</c> in the API assembly, paired with how its failure becomes visible. A new
    /// one has to be added here deliberately, with a reason — which is the point.
    /// </summary>
    private static readonly Dictionary<string, string> VisibilityByService = new(StringComparer.Ordinal)
    {
        // Heartbeat plus a paired health check on /health/ready.
        [nameof(WorkflowEmailHostedService)] = WorkflowEmailHeartbeatHealthCheck.JobName,
        [nameof(WorkflowTimerHostedService)] = WorkflowTimerHeartbeatHealthCheck.JobName,
        [nameof(ReservationExpiryHostedService)] = ReservationExpiryHeartbeatHealthCheck.JobName,
        [nameof(FirstDoseSweepHostedService)] = FirstDoseSweepHeartbeatHealthCheck.JobName,
        [nameof(StockExpiryHostedService)] = StockExpiryHeartbeatHealthCheck.JobName,
        [nameof(WebhookDeliveryHostedService)] = WebhookDeliveryHeartbeatHealthCheck.JobName,
        [nameof(AppointmentReminderHostedService)] = AppointmentReminderHeartbeatHealthCheck.JobName,
        [nameof(QueueTaskEscalationHostedService)] = QueueTaskEscalationHeartbeatHealthCheck.JobName,

        // Watched by its backlog instead, which is a STRONGER signal than a heartbeat: a dispatcher that ticks
        // without draining anything is also broken, and OutboxHealthCheck sees that where a heartbeat would
        // not.
        [nameof(OutboxDispatcherHostedService)] = "outbox-backlog",

        // Not a sweep. Runs once at startup and exits on purpose, so "it has not ticked recently" is its
        // normal and correct state -- a heartbeat check here would go Degraded a few minutes after every boot
        // and stay there, which is worse than no check because somebody would learn to ignore it.
        [nameof(ReferenceDataBootstrapper)] = "one-shot at startup"
    };

    [Fact]
    public void EveryBackgroundServiceDeclaresHowItsFailureBecomesVisible()
    {
        var services = typeof(Program).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(BackgroundService).IsAssignableFrom(type))
            .Select(type => type.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        Assert.NotEmpty(services);

        var undeclared = services.Where(name => !VisibilityByService.ContainsKey(name)).ToList();

        Assert.True(
            undeclared.Count == 0,
            "These background services have no declared operational visibility, so if one stopped nothing "
            + "would notice -- give it a heartbeat and a health check, or add it here with the reason it does "
            + "not need one: " + string.Join(", ", undeclared));

        // And the other direction: an entry left behind for a service that no longer exists is a comment
        // describing something untrue.
        var stale = VisibilityByService.Keys.Where(name => !services.Contains(name)).ToList();

        Assert.True(stale.Count == 0, "These entries name services that no longer exist: " + string.Join(", ", stale));
    }

    [Fact]
    public void EverySweepThatClaimsAHeartbeatActuallyRecordsOne()
    {
        // The claim above is a dictionary entry, which is prose. This checks it against the code: the service
        // must reference the heartbeat abstraction at all, which it cannot do without taking it as a
        // dependency.
        string[] heartbeatSweeps =
        [
            nameof(WorkflowEmailHostedService),
            nameof(WorkflowTimerHostedService),
            nameof(ReservationExpiryHostedService),
            nameof(FirstDoseSweepHostedService),
            nameof(StockExpiryHostedService),
            nameof(AppointmentReminderHostedService),
            nameof(QueueTaskEscalationHostedService)
        ];

        foreach (var name in heartbeatSweeps)
        {
            var type = typeof(Program).Assembly.GetTypes().Single(t => t.Name == name);

            var takesHeartbeat = type
                .GetConstructors(BindingFlags.Public | BindingFlags.Instance)
                .Any(constructor => constructor.GetParameters()
                    .Any(parameter => parameter.ParameterType == typeof(IWorkflowHeartbeat)));

            Assert.True(takesHeartbeat, $"{name} is listed as reporting a heartbeat but does not take IWorkflowHeartbeat.");
        }
    }
}
