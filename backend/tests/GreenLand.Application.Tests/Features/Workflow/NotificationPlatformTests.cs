using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.ValueObjects;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Workflow;

public class NotificationPlatformTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(DateTimeOffset.UtcNow);
    private readonly FakeEmailService _emailService = new();

    private readonly AppUser _recipient;

    public NotificationPlatformTests()
    {
        _recipient = AppUser.Create("recipient", "hash", PersonName.Create("Rana", "Nasser"), ContactInfo.Create("rana@example.com"));
        _fixture.DbContext.AppUsers.Add(_recipient);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private WorkflowNotifier Notifier() => new(_fixture.DbContext);

    private WorkflowEmailDispatcher Dispatcher() =>
        new(_fixture.DbContext, _clock, _emailService, NullLogger<WorkflowEmailDispatcher>.Instance);

    [Fact]
    public async Task Notify_QueuesEmailDeliveryWithSnapshottedAddress()
    {
        await Notifier().NotifyAsync(_recipient.Id, "Approval required", "Approve leave.", "task-assigned");
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var delivery = _fixture.DbContext.WorkflowNotificationDeliveries.Single();
        Assert.Equal("rana@example.com", delivery.RecipientAddress);
        Assert.Equal(WorkflowDeliveryStatus.Pending, delivery.Status);
    }

    [Fact]
    public async Task Notify_KeepsAnExplicitLink_AndLeavesNonTaskNoticesUnlinked()
    {
        // The task fallback (/workflow/tasks/{id}) is covered end to end by
        // HrLeaveWorkflowIntegrationTests, which has a real task row to point at.
        await Notifier().NotifyAsync(_recipient.Id, "Done", "Approved.", "workflow-outcome",
            deepLink: "/hr/leave-requests/1");
        await Notifier().NotifyAsync(_recipient.Id, "FYI", "Something happened.", "workflow-step");
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var links = _fixture.DbContext.WorkflowNotifications.Select(n => n.DeepLink).ToList();
        Assert.Contains("/hr/leave-requests/1", links);
        Assert.Contains(null, links);
    }

    [Theory]
    [InlineData("hr", "LeaveRequest", "a1", "/hr/leave-requests/a1")]
    [InlineData("inventory", "PurchaseRequisition", "b2", "/inventory/requisitions/b2")]
    [InlineData("pharmacy", "PharmacyAuthorizationRequest", "c3", "/pharmacy/authorizations")]
    [InlineData("billing", "CreditLimitApproval", "d4", null)]
    [InlineData("lab", "Unknown", "e5", null)]
    public void SourceLinks_MapKnownTypes_AndNeverGuess(string module, string type, string id, string? expected) =>
        Assert.Equal(expected, WorkflowSourceLinks.For(module, type, id));

    [Fact]
    public async Task Notify_RespectsDisabledCategoryPreference()
    {
        _fixture.DbContext.WorkflowNotificationPreferences.Add(
            WorkflowNotificationPreference.Create(_recipient.Id, "task-assigned", emailEnabled: false));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        await Notifier().NotifyAsync(_recipient.Id, "Approval required", "Approve leave.", "task-assigned");
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Single(_fixture.DbContext.WorkflowNotifications.ToList());
        Assert.Empty(_fixture.DbContext.WorkflowNotificationDeliveries.ToList());
    }

    [Fact]
    public async Task Notify_EscalationOverridesDisabledPreference()
    {
        _fixture.DbContext.WorkflowNotificationPreferences.Add(
            WorkflowNotificationPreference.Create(_recipient.Id, "escalation", emailEnabled: false));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        await Notifier().NotifyAsync(_recipient.Id, "Task overdue", "Escalated.", "escalation");
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Single(_fixture.DbContext.WorkflowNotificationDeliveries.ToList());
    }

    [Fact]
    public async Task Dispatch_SendsDueDeliveryAndEscapesHtml()
    {
        await Notifier().NotifyAsync(_recipient.Id, "Hello", "Line with <tags> & symbols.", "task-assigned");
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var sent = await Dispatcher().DispatchDueAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(1, sent);
        var (to, subject, htmlBody) = Assert.Single(_emailService.Sent);
        Assert.Equal("rana@example.com", to);
        Assert.Equal("Hello", subject);
        Assert.Contains("&lt;tags&gt;", htmlBody);
        Assert.Equal(WorkflowDeliveryStatus.SentToProvider,
            _fixture.DbContext.WorkflowNotificationDeliveries.Single().Status);
    }

    [Fact]
    public async Task Dispatch_FailureBacksOffThenDeadLettersAfterBudget()
    {
        await Notifier().NotifyAsync(_recipient.Id, "Hello", "Body.", "task-assigned");
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        _emailService.NextFailure = new InvalidOperationException("SMTP down.");

        await Dispatcher().DispatchDueAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var delivery = _fixture.DbContext.WorkflowNotificationDeliveries.Single();
        Assert.Equal(WorkflowDeliveryStatus.Failed, delivery.Status);
        Assert.Equal(1, delivery.AttemptCount);
        Assert.NotNull(delivery.NextAttemptAt);

        // Not due again yet: nothing dispatches.
        Assert.Equal(0, await Dispatcher().DispatchDueAsync(CancellationToken.None));

        // Exhaust the attempt budget.
        for (var attempt = 2; attempt <= 5; attempt++)
        {
            _clock.UtcNow = _clock.UtcNow.AddHours(2);
            await Dispatcher().DispatchDueAsync(CancellationToken.None);
            _fixture.DbContext.ChangeTracker.Clear();
        }

        Assert.Equal(WorkflowDeliveryStatus.DeadLettered,
            _fixture.DbContext.WorkflowNotificationDeliveries.Single().Status);
        Assert.Empty(_emailService.Sent);
    }

    [Fact]
    public void TemplateVersion_PublishedIsImmutable()
    {
        var template = WorkflowNotificationTemplate.Create("WF_TEST", WorkflowNotificationChannel.InApp, "en", null);
        var version = WorkflowNotificationTemplateVersion.Create(template.Id, 1, "Subject", "Body", "name");
        version.Publish(_recipient.Id, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => version.UpdateContent("New", "New", ""));
    }

    public void Dispose() => _fixture.Dispose();
}
