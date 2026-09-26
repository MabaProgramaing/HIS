using System.Reflection;
using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Hr.Integration.EventHandlers;
using GreenLand.Application.Features.Pharmacy.Credentials;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence.Integration;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The two HR-sourced pharmacy inbox consumers label their rows with HR's own vocabulary (HIS-226).
///
/// <para>
/// <b>What these tests pin, and what the task turned out not to be.</b> The label a consumer writes into
/// <c>InboxMessages.MessageType</c> used to be a re-declared string literal that agreed with
/// <c>IntegrationEventTypes</c> by coincidence of spelling. It now <i>is</i> that constant. What that fixes is
/// <b>reporting</b>, not delivery: the pharmacy governance screen shows the last <c>MessageType</c> per source
/// beside the <c>OutboxMessages.EventType</c> HR writes for the same event, so a change to the vocabulary
/// would have made the two halves of one story read differently.
/// </para>
///
/// <para>
/// <b>Delivery was never at risk, and <see cref="ThePublisherAndTheConsumerAreSiblingsOnOneDomainEvent"/>
/// is here to say so permanently.</b> Both handlers are
/// <c>INotificationHandler&lt;DomainEventNotification&lt;CredentialExpiredDomainEvent&gt;&gt;</c> — siblings on
/// one in-process domain event, not a publisher and a subscriber joined by a string. Pharmacy never reads the
/// outbox and never read the constant, and <c>IInboxGuard</c> dedupes on <c>(messageId, source)</c> with the
/// message type as a descriptive column. So renaming the constant could not have stopped pharmacy receiving
/// anything; it is a compile error at the two call sites now, and was inert before.
/// </para>
/// </summary>
public class PharmacyCredentialInboxBindingTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task AnExpiredCredentialWritesAnInboxRowCarryingTheCatalogueWord()
    {
        var world = await BuildAsync(new DateOnly(2026, 5, 29));

        // The real guard, not the fake one: FakeInboxGuard discards messageType, so no existing test
        // could ever have seen the label this task is about.
        var inbox = new InboxGuard(_fixture.DbContext, _clock);

        await new CredentialExpiredPharmacyHandler(_fixture.DbContext, inbox, _clock).Handle(
            new DomainEventNotification<CredentialExpiredDomainEvent>(
                new CredentialExpiredDomainEvent(world.CredentialId, world.EmployeeId, new DateOnly(2026, 5, 29))),
            CancellationToken.None);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var row = await _fixture.DbContext.InboxMessages.AsNoTracking().SingleAsync();

        Assert.Equal("hr", row.Source);
        Assert.Equal(IntegrationEventTypes.CredentialExpired, row.MessageType);

        // And the business effect landed in the same save, which is the point of the guard.
        Assert.True(await _fixture.DbContext.PharmacyPermissionSuspensions.AsNoTracking().AnyAsync());
    }

    [Fact]
    public async Task EmploymentEndingWritesAnInboxRowCarryingTheCatalogueWord()
    {
        var world = await BuildAsync(new DateOnly(2027, 1, 1));
        var inbox = new InboxGuard(_fixture.DbContext, _clock);

        await new EmployeeTerminatedPharmacyHandler(_fixture.DbContext, inbox, _clock).Handle(
            new DomainEventNotification<EmployeeTerminatedDomainEvent>(
                new EmployeeTerminatedDomainEvent(world.EmployeeId, EmploymentStatus.Active)),
            CancellationToken.None);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var row = await _fixture.DbContext.InboxMessages.AsNoTracking().SingleAsync();

        Assert.Equal("hr", row.Source);
        Assert.Equal(IntegrationEventTypes.EmployeeTerminated, row.MessageType);
    }

    [Fact]
    public void EveryHrSourcedInboxConsumer_NamesAnEventHrActuallyPublishes()
    {
        // The guard the census missed: a consumer that invents a label HR never publishes is invisible
        // to a reference count on the constant, because there is no reference to count.
        var consumers = typeof(CredentialExpiredPharmacyHandler).Assembly.GetTypes()
            .Select(t => (Type: t, Source: ConstantOrNull(t, "InboxSource"), MessageType: ConstantOrNull(t, "InboxMessageType")))
            .Where(x => x.Source is not null && x.MessageType is not null)
            .ToList();

        var fromHr = consumers.Where(x => x.Source == "hr").ToList();

        // Two today. If a third appears, it is caught by the assertion below rather than by review.
        Assert.Equal(2, fromHr.Count);

        foreach (var consumer in fromHr)
        {
            Assert.Contains(
                consumer.MessageType,
                IntegrationEventTypes.All);
        }

        // The four emr-sourced and one workflow-sourced consumers are deliberately NOT held to this:
        // there is no EMR or Workflow event catalogue for them to agree with, so their labels are
        // self-describing and have nothing to diverge from. Asserting their population keeps that
        // statement honest rather than assumed.
        Assert.Equal(4, consumers.Count(x => x.Source == "emr"));
        Assert.Equal(1, consumers.Count(x => x.Source == "workflow"));
    }

    [Fact]
    public void ThePublisherAndTheConsumerAreSiblingsOnOneDomainEvent()
    {
        // The real binding, and the reason a rename of the constant was never a delivery risk: both
        // handlers are reached by MediatR through the same closed generic interface, which is a
        // compile-time symbol already.
        AssertBothSubscribeTo<CredentialExpiredDomainEvent>(
            typeof(CredentialExpiredIntegrationEventHandler), typeof(CredentialExpiredPharmacyHandler));

        AssertBothSubscribeTo<EmployeeTerminatedDomainEvent>(
            typeof(EmployeeTerminatedIntegrationEventHandler), typeof(EmployeeTerminatedPharmacyHandler));
    }

    // ---- helpers -------------------------------------------------------------------------------------

    private static void AssertBothSubscribeTo<TDomainEvent>(Type publisher, Type consumer)
        where TDomainEvent : IDomainEvent
    {
        var expected = typeof(INotificationHandler<>).MakeGenericType(typeof(DomainEventNotification<TDomainEvent>));

        Assert.True(expected.IsAssignableFrom(publisher), $"{publisher.Name} does not handle {expected.Name}");
        Assert.True(expected.IsAssignableFrom(consumer), $"{consumer.Name} does not handle {expected.Name}");
    }

    private static string? ConstantOrNull(Type type, string name) =>
        type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static) is { IsLiteral: true } field
            ? field.GetRawConstantValue() as string
            : null;

    private sealed record World(Guid EmployeeId, Guid CredentialId);

    private async Task<World> BuildAsync(DateOnly expiry)
    {
        var db = _fixture.DbContext;

        var appUser = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));

        db.AppUsers.Add(appUser);
        await db.SaveChangesAsync();

        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Pharmacy");
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "Pharmacy", OrgUnitType.Department);
        var job = Job.Create("PHARM", "Pharmacist", jobFamily.Id);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);

        var employee = Employee.Create(
            "EMP-001", PersonName.Create("Pat", "Pharm"), Gender.Female, new DateOnly(1985, 4, 2),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        employee.LinkAppUser(appUser.Id);

        db.AddRange(organization, facility, jobFamily, orgUnit, job, position, employee);
        await db.SaveChangesAsync();

        // The gating category, because the credential handler only suspends for a professional licence.
        var credential = Credential.Create(
            employee.Id, CredentialCategory.ProfessionalLicense, "LIC-12345", "National Pharmacy Board", null,
            new DateOnly(2020, 1, 1), expiry, null, null);

        credential.SubmitForVerification();
        credential.MarkVerified("Registrar", _clock.UtcNow, "Register lookup", "board.example", true);

        db.Credentials.Add(credential);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World(employee.Id, credential.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
