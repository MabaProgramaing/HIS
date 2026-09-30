using GreenLand.Domain.Entities.Integration;

namespace GreenLand.Domain.Tests.Entities.Integration;

public class WebhookSubscriptionTests
{
    private static WebhookSubscription New(params string[] events) =>
        WebhookSubscription.Create(Guid.NewGuid(), "  https://example.com/hooks  ", "  shop  ", events.Length == 0 ? ["billing.sales-invoice.posted"] : events);

    [Fact]
    public void Create_TrimsAndNormalisesEventTypes()
    {
        var subscription = WebhookSubscription.Create(
            Guid.NewGuid(), " https://example.com/h ", " d ", [" b.two", "a.one", "b.two", ""]);

        Assert.Equal("https://example.com/h", subscription.Url);
        Assert.Equal("d", subscription.Description);
        Assert.Equal(["a.one", "b.two"], subscription.EventTypes.ToArray());
        Assert.True(subscription.IsActive);
        Assert.Equal(1, subscription.SecretVersion);
    }

    [Fact]
    public void Create_NeedsAnApplicationAUrlAndAnEvent()
    {
        Assert.Throws<ArgumentException>(() => WebhookSubscription.Create(Guid.Empty, "https://x.com", null, ["a"]));
        Assert.Throws<ArgumentException>(() => WebhookSubscription.Create(Guid.NewGuid(), " ", null, ["a"]));
        Assert.Throws<ArgumentException>(() => WebhookSubscription.Create(Guid.NewGuid(), "https://x.com", null, []));
        Assert.Throws<ArgumentException>(() => WebhookSubscription.Create(Guid.NewGuid(), "https://x.com", null, ["a,b"]));
    }

    [Fact]
    public void RotateSecret_BumpsTheVersion_EachTime()
    {
        var subscription = New();

        subscription.RotateSecret();
        subscription.RotateSecret();

        Assert.Equal(3, subscription.SecretVersion);
    }

    [Fact]
    public void Wants_OnlyWhenActiveAndListening()
    {
        var subscription = New("billing.sales-invoice.posted");

        Assert.True(subscription.Wants("billing.sales-invoice.posted"));
        Assert.False(subscription.Wants("billing.sales-invoice.paid"));
        Assert.False(subscription.Wants("billing.sales-invoice.posted.extra"));

        subscription.Deactivate();
        Assert.False(subscription.Wants("billing.sales-invoice.posted"));

        subscription.Reactivate();
        Assert.True(subscription.Wants("billing.sales-invoice.posted"));
    }

    [Fact]
    public void Update_ReplacesTheDestination_ButNotTheSecretVersion()
    {
        var subscription = New();

        subscription.Update("https://other.example.com/x", null, ["billing.sales-invoice.paid"]);

        Assert.Equal("https://other.example.com/x", subscription.Url);
        Assert.Equal(["billing.sales-invoice.paid"], subscription.EventTypes.ToArray());
        Assert.Equal(1, subscription.SecretVersion);
        Assert.Throws<ArgumentException>(() => subscription.Update("https://x.com", null, []));
    }
}

public class WebhookDeliveryTests
{
    private static readonly DateTimeOffset Start = new(2026, 9, 21, 12, 0, 0, TimeSpan.Zero);

    private static WebhookDelivery Queued() =>
        WebhookDelivery.Queue(Guid.NewGuid(), Guid.NewGuid(), "billing.sales-invoice.posted", "{\"a\":1}", Start);

    [Fact]
    public void AFreshDelivery_IsPendingAndDueImmediately()
    {
        var delivery = Queued();

        Assert.Equal(WebhookDeliveryStatus.Pending, delivery.Status);
        Assert.Equal(0, delivery.Attempts);
        Assert.True(delivery.IsDue(Start));
        Assert.False(delivery.IsDue(Start.AddSeconds(-1)));
    }

    [Fact]
    public void Success_EndsTheDelivery_AndRecordsTheAnswer()
    {
        var delivery = Queued();

        delivery.RecordSuccess(204, Start.AddSeconds(3));

        Assert.Equal(WebhookDeliveryStatus.Delivered, delivery.Status);
        Assert.Equal(1, delivery.Attempts);
        Assert.Equal(204, delivery.LastStatusCode);
        Assert.Equal(Start.AddSeconds(3), delivery.DeliveredAt);
        Assert.Null(delivery.LastError);
        Assert.False(delivery.IsDue(Start.AddYears(1)));
    }

    /// <summary>A flaky receiver is tried again soon; a dead one is not hammered.</summary>
    [Fact]
    public void Failures_BackOffAndThenGiveUp()
    {
        var delivery = Queued();
        var at = Start;
        var expectedPauses = new[]
        {
            TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(30), TimeSpan.FromHours(2), TimeSpan.FromHours(6),
        };

        for (var attempt = 1; attempt < WebhookDelivery.MaxAttempts; attempt++)
        {
            delivery.RecordFailure(500, "HTTP 500", at);

            Assert.Equal(WebhookDeliveryStatus.Pending, delivery.Status);
            Assert.Equal(attempt, delivery.Attempts);
            Assert.Equal(at + expectedPauses[attempt - 1], delivery.NextAttemptAt);
            Assert.False(delivery.IsDue(at));
            Assert.True(delivery.IsDue(delivery.NextAttemptAt));

            at = delivery.NextAttemptAt;
        }

        delivery.RecordFailure(null, "timed out", at);

        Assert.Equal(WebhookDeliveryStatus.Failed, delivery.Status);
        Assert.Equal(WebhookDelivery.MaxAttempts, delivery.Attempts);
        Assert.Equal("timed out", delivery.LastError);
        Assert.False(delivery.IsDue(at.AddYears(1)));
    }

    [Fact]
    public void ADoneDelivery_CannotBeAttemptedAgain()
    {
        var delivered = Queued();
        delivered.RecordSuccess(200, Start);

        Assert.Throws<InvalidOperationException>(() => delivered.RecordSuccess(200, Start));
        Assert.Throws<InvalidOperationException>(() => delivered.RecordFailure(500, "x", Start));
        Assert.Throws<InvalidOperationException>(() => delivered.Abandon("x", Start));
    }

    [Fact]
    public void Requeue_GivesAParkedDeliveryAFreshRun_AndOnlyThen()
    {
        var delivery = Queued();

        Assert.Throws<InvalidOperationException>(() => delivery.Requeue(Start));

        for (var i = 0; i < WebhookDelivery.MaxAttempts; i++)
            delivery.RecordFailure(500, "HTTP 500", Start);

        delivery.Requeue(Start.AddDays(1));

        Assert.Equal(WebhookDeliveryStatus.Pending, delivery.Status);
        Assert.Equal(0, delivery.Attempts);
        Assert.True(delivery.IsDue(Start.AddDays(1)));
    }

    [Fact]
    public void Abandon_ParksWithoutCountingAnAttempt_AndCanBeRequeued()
    {
        var delivery = Queued();

        delivery.Abandon("The subscription is switched off.", Start);

        Assert.Equal(WebhookDeliveryStatus.Failed, delivery.Status);
        Assert.Equal(0, delivery.Attempts);
        Assert.Equal("The subscription is switched off.", delivery.LastError);

        delivery.Requeue(Start);
        Assert.Equal(WebhookDeliveryStatus.Pending, delivery.Status);
    }

    [Fact]
    public void ALongErrorIsTruncated()
    {
        var delivery = Queued();

        delivery.RecordFailure(500, new string('x', 2000), Start);

        Assert.Equal(500, delivery.LastError!.Length);
    }

    [Fact]
    public void Queue_RequiresItsParts()
    {
        Assert.Throws<ArgumentException>(() => WebhookDelivery.Queue(Guid.Empty, Guid.NewGuid(), "t", "{}", Start));
        Assert.Throws<ArgumentException>(() => WebhookDelivery.Queue(Guid.NewGuid(), Guid.NewGuid(), " ", "{}", Start));
        Assert.Throws<ArgumentException>(() => WebhookDelivery.Queue(Guid.NewGuid(), Guid.NewGuid(), "t", " ", Start));
    }
}
