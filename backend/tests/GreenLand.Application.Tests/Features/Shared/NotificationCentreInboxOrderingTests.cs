using GreenLand.Application.Features.Notifications;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Shared;

/// <summary>
/// The inbox is ordered by when a notification was created (HIS-147).
///
/// <para>
/// <b>The defect, and the mechanism that predicts it.</b> The query ordered by <c>Id</c>. Ids are
/// <c>Guid.CreateVersion7()</c>, which is time-ordered <b>to the millisecond and random below that</b>.
/// So any two notifications created inside the same millisecond came back in arbitrary order from a
/// list that promises "newest first" -- and that is not a rare case: it is every fan-out and every
/// batch the outbox dispatches together. The symptom was
/// <c>NotificationCentreTests.Inbox_IsMine_NewestFirst_…</c> failing in roughly <b>two whole-suite
/// runs in five</b>.
/// </para>
///
/// <para>
/// <b>Why these tests run on PostgreSQL.</b> The fixed query orders by <c>CreatedAt</c>, and the
/// SQLite provider the rest of the suite uses <b>cannot translate a <c>DateTimeOffset</c> ORDER BY at
/// all</b> -- it throws <c>NotSupportedException</c> outright. The old code's own comment cited that
/// limitation as the reason for ordering by Id. That was a true statement about the test provider and
/// the wrong conclusion about the query: bending production code to suit SQLite is what produced a
/// user-facing defect. So the query is correct for the database this ships on, and its ordering is
/// asserted where the ordering is real.
/// </para>
///
/// <para>
/// <b>These tests do not wait for the flake.</b> The collision is <b>constructed</b>: two rows whose
/// id order and creation order deliberately disagree, so Id-ordering is wrong every single time
/// rather than two times in five. Repeated runs are a sanity check afterwards, not the evidence --
/// at the observed rate, three consecutive passes happen by luck about one time in four.
/// </para>
/// </summary>
public class NotificationCentreInboxOrderingTests : IDisposable
{
    private readonly PostgresFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new();
    private Guid _recipientId;

    [RequiresPostgresFact]
    public async Task WhenTheIdOrderAndTheCreationOrderDisagree_TheInboxFollowsTheCreationOrder()
    {
        await RecipientAsync();

        // Two rows, then the timestamps assigned so that the row with the SMALLER id is the NEWER
        // one. That inversion is the whole defect: ordering by Id necessarily returns them the wrong
        // way round, whichever id the generator happened to produce first.
        var first = Seed("First created");
        var second = Seed("Second created");

        var older = first.CompareTo(second) < 0 ? second : first;
        var newer = first.CompareTo(second) < 0 ? first : second;

        var at = new DateTimeOffset(2026, 9, 23, 12, 0, 0, TimeSpan.Zero);
        await StampAsync(older, at);
        await StampAsync(newer, at.AddMinutes(5));

        var inbox = await InboxAsync();

        // Before HIS-147 this returned the two in id order, which is the opposite of what the list
        // promises. There is no tolerance here on purpose: an assertion that accepted either order
        // would pass while leaving the inbox unordered, which is the behaviour being fixed.
        Assert.Equal([newer, older], inbox.Items.Select(n => n.Id));
    }

    [RequiresPostgresFact]
    public async Task RowsSharingACreatedAt_StillComeBackInOneDefinedOrder()
    {
        await RecipientAsync();

        // The sub-millisecond case the old ordering could never get right. Nothing can say which of
        // these is "newer" -- they are not -- but a paged list still needs ONE answer, or a row can
        // appear on two pages or on neither.
        var at = new DateTimeOffset(2026, 9, 23, 12, 0, 0, TimeSpan.Zero);
        var a = Seed("Same instant A");
        var b = Seed("Same instant B");
        await StampAsync(a, at);
        await StampAsync(b, at);

        var firstRead = await InboxAsync();
        var secondRead = await InboxAsync();

        Assert.Equal(firstRead.Items.Select(n => n.Id), secondRead.Items.Select(n => n.Id));

        // And the stated tie-break is Id descending, so the order is predictable rather than merely
        // repeatable.
        Assert.Equal(
            new[] { a, b }.OrderByDescending(id => id),
            firstRead.Items.Select(n => n.Id));
    }

    [RequiresPostgresFact]
    public async Task TheInboxIsStillMineOnly_AndStillNewestFirstAcrossMinutes()
    {
        await RecipientAsync();

        var stranger = await UserAsync("stranger");

        var at = new DateTimeOffset(2026, 9, 23, 12, 0, 0, TimeSpan.Zero);
        var oldest = Seed("Low stock");
        var middle = Seed("Expiring lot");
        var newest = Seed("Approve PO");
        var theirs = Seed("Not mine", stranger);

        await StampAsync(oldest, at.AddMinutes(-3));
        await StampAsync(middle, at.AddMinutes(-2));
        await StampAsync(newest, at.AddMinutes(-1));
        await StampAsync(theirs, at);

        var inbox = await InboxAsync();

        // The assertion the SQLite test used to make, kept intact and moved to where it can run.
        Assert.Equal(3, inbox.TotalCount);
        Assert.Equal(["Approve PO", "Expiring lot", "Low stock"], inbox.Items.Select(n => n.Title));
    }

    // ---- Harness ---------------------------------------------------------------------------------

    private async Task<PagedResultView> InboxAsync()
    {
        var result = await new ListMyNotificationsQueryHandler(_fixture.DbContext, _currentUser)
            .Handle(new ListMyNotificationsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        return new PagedResultView(
            result.Value.TotalCount,
            result.Value.Items.Select(i => new ItemView(i.Id, i.Title)).ToList());
    }

    private sealed record ItemView(Guid Id, string Title);

    private sealed record PagedResultView(int TotalCount, IReadOnlyList<ItemView> Items);

    private Guid Seed(string title, Guid? recipientId = null)
    {
        var notification = WorkflowNotification.Create(
            recipientId ?? _recipientId, title, "body", "inventory-alert", deepLink: "/inventory/items");

        _fixture.DbContext.WorkflowNotifications.Add(notification);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return notification.Id;
    }

    /// <summary>
    /// Sets the created time after the insert, because the audit interceptor stamps <c>CreatedAt</c>
    /// on Added entries and leaves it alone on Modified ones. This is the step the old seed helper
    /// was missing entirely.
    /// </summary>
    private async Task StampAsync(Guid id, DateTimeOffset createdAt)
    {
        var notification = await _fixture.DbContext.WorkflowNotifications.FindAsync(id)
                           ?? throw new InvalidOperationException($"notification {id} was not seeded");

        notification.CreatedAt = createdAt;
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task RecipientAsync()
    {
        _recipientId = await UserAsync("recipient");
        _currentUser.UserId = _recipientId;
    }

    private async Task<Guid> UserAsync(string username)
    {
        var user = AppUser.Create(
            username, "hash", PersonName.Create("Note", "Recipient"), ContactInfo.Create($"{username}@example.test"));

        _fixture.DbContext.AppUsers.Add(user);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return user.Id;
    }

    public void Dispose() => _fixture.Dispose();
}
