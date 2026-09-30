using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Pharmacy.Credentials;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>The credential rules on their own (spec §42; HIS-098).</summary>
public class PharmacistCredentialRuleTests
{
    private static readonly DateOnly Today = new(2026, 6, 1);

    [Fact]
    public void AnExpiringLicenceStillWorks_AnUnverifiedOneDoesNot()
    {
        // Blocking on "Expiring" would stop a pharmacist working a month before their licence runs out.
        Assert.True(PharmacyCredentialRules.Allows(CredentialVerificationStatus.Expiring));
        Assert.True(PharmacyCredentialRules.Allows(CredentialVerificationStatus.Verified));

        // An unverified licence is a claim somebody typed, not a credential.
        Assert.False(PharmacyCredentialRules.Allows(CredentialVerificationStatus.Draft));
        Assert.False(PharmacyCredentialRules.Allows(CredentialVerificationStatus.PendingVerification));
        Assert.False(PharmacyCredentialRules.Allows(CredentialVerificationStatus.Expired));
        Assert.False(PharmacyCredentialRules.Allows(CredentialVerificationStatus.Suspended));
        Assert.False(PharmacyCredentialRules.Allows(CredentialVerificationStatus.Revoked));
        Assert.False(PharmacyCredentialRules.Allows(CredentialVerificationStatus.Rejected));
    }

    [Fact]
    public void TheDateBeatsTheStatusNobodyUpdated()
    {
        // The case the gate exists for: a licence marked Verified whose expiry passed last week and
        // which nobody in HR has touched since.
        Assert.False(PharmacyCredentialRules.LicencePermits(
            CredentialVerificationStatus.Verified, new DateOnly(2026, 5, 20), Today));

        Assert.True(PharmacyCredentialRules.LicencePermits(
            CredentialVerificationStatus.Verified, new DateOnly(2027, 5, 20), Today));

        // A licence with no recorded expiry is not treated as expired.
        Assert.True(PharmacyCredentialRules.LicencePermits(CredentialVerificationStatus.Verified, null, Today));
    }

    [Fact]
    public void ExpiringIsAWarningWindow_NotAnExpiry()
    {
        Assert.True(PharmacyCredentialRules.IsExpiring(new DateOnly(2026, 6, 20), Today));
        Assert.True(PharmacyCredentialRules.IsExpiring(Today, Today));
        Assert.False(PharmacyCredentialRules.IsExpiring(new DateOnly(2026, 8, 1), Today));

        // Already gone is not "expiring".
        Assert.False(PharmacyCredentialRules.IsExpiring(new DateOnly(2026, 5, 1), Today));
        Assert.True(PharmacyCredentialRules.HasExpired(new DateOnly(2026, 5, 1), Today));
    }

    [Fact]
    public void ASuspensionBitesFromItsDate_NotFromWhenItWasRecorded()
    {
        var suspension = PharmacyPermissionSuspension.Raise(
            Guid.NewGuid(), PharmacySuspensionReason.CredentialExpired, new DateOnly(2026, 5, 29));

        // The notice arrived late; the block still covers the days the licence was already gone.
        Assert.True(suspension.IsInForceOn(new DateOnly(2026, 5, 29)));
        Assert.True(suspension.IsInForceOn(Today));
        Assert.False(suspension.IsInForceOn(new DateOnly(2026, 5, 28)));
    }

    [Fact]
    public void LiftingASuspensionRequiresAReason_AndHappensOnce()
    {
        var suspension = PharmacyPermissionSuspension.Raise(
            Guid.NewGuid(), PharmacySuspensionReason.CredentialExpired, Today);

        Assert.Throws<ArgumentException>(() => suspension.Lift(Guid.NewGuid(), DateTimeOffset.UtcNow, "  "));

        suspension.Lift(Guid.NewGuid(), DateTimeOffset.UtcNow, "Licence renewed, verified against the register.");

        Assert.True(suspension.IsLifted);
        Assert.False(suspension.IsInForceOn(Today));

        Assert.Throws<InvalidOperationException>(() =>
            suspension.Lift(Guid.NewGuid(), DateTimeOffset.UtcNow, "Again"));
    }

    [Fact]
    public void SuspendingByHandRequiresAReason()
    {
        Assert.Throws<ArgumentException>(() => PharmacyPermissionSuspension.Raise(
            Guid.NewGuid(), PharmacySuspensionReason.Manual, Today));

        var withReason = PharmacyPermissionSuspension.Raise(
            Guid.NewGuid(), PharmacySuspensionReason.Manual, Today, note: "Under investigation.");

        Assert.Equal("Under investigation.", withReason.Note);
    }
}

/// <summary>The gate and the HR events against a real employee (spec §42; HIS-098).</summary>
public class PharmacistCredentialTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeInboxGuard _inbox = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero));

    private static readonly DateOnly Today = new(2026, 6, 1);

    [Fact]
    public async Task AUserWithNoEmployeeRecordIsNotBlocked()
    {
        var user = await UserAsync("stranger");

        // Pharmacy does not own the employment register. Refusing everybody HR has not linked yet
        // would stop the pharmacy working on the morning this deploys.
        Assert.Null(await PharmacyCredentialGate.CheckAsync(_fixture.DbContext, user, Today, CancellationToken.None));
    }

    [Fact]
    public async Task AVerifiedLicenceLetsThroughAndAnExpiredOneDoesNot()
    {
        var world = await BuildAsync(CredentialVerificationStatus.Verified, new DateOnly(2027, 1, 1));

        Assert.Null(await PharmacyCredentialGate.CheckAsync(
            _fixture.DbContext, world.AppUserId, Today, CancellationToken.None));

        // The same licence, a year later: the date decides even though nobody changed the status.
        var later = await PharmacyCredentialGate.CheckAsync(
            _fixture.DbContext, world.AppUserId, new DateOnly(2027, 6, 1), CancellationToken.None);

        Assert.NotNull(later);
        Assert.Equal("Pharmacy.CredentialInvalid", later!.Code);
    }

    [Fact]
    public async Task AnUnverifiedLicenceBlocks()
    {
        var world = await BuildAsync(CredentialVerificationStatus.PendingVerification, new DateOnly(2027, 1, 1));

        var block = await PharmacyCredentialGate.CheckAsync(
            _fixture.DbContext, world.AppUserId, Today, CancellationToken.None);

        Assert.NotNull(block);
        Assert.Equal("Pharmacy.CredentialInvalid", block!.Code);
    }

    [Fact]
    public async Task ALicenceOfAnotherKindDoesNotGateDispensing()
    {
        // A BLS card is a real credential and it is not what makes dispensing lawful.
        var world = await BuildAsync(
            CredentialVerificationStatus.Expired, new DateOnly(2025, 1, 1), CredentialCategory.Bls);

        Assert.Null(await PharmacyCredentialGate.CheckAsync(
            _fixture.DbContext, world.AppUserId, Today, CancellationToken.None));
    }

    [Fact]
    public async Task AnExpiryNoticeThatArrivesLate_BlocksFromTheExpiryDate()
    {
        var world = await BuildAsync(CredentialVerificationStatus.Expired, new DateOnly(2026, 5, 29));

        await new CredentialExpiredPharmacyHandler(_fixture.DbContext, _inbox, _clock).Handle(
            new DomainEventNotification<CredentialExpiredDomainEvent>(
                new CredentialExpiredDomainEvent(world.CredentialId, world.EmployeeId, new DateOnly(2026, 5, 29))),
            CancellationToken.None);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var suspension = await _fixture.DbContext.PharmacyPermissionSuspensions.AsNoTracking().SingleAsync();

        // Three days late; the block still covers the days nobody was licensed for.
        Assert.Equal(new DateOnly(2026, 5, 29), suspension.EffectiveFrom);
        Assert.Equal(PharmacySuspensionReason.CredentialExpired, suspension.Reason);

        var block = await PharmacyCredentialGate.CheckAsync(
            _fixture.DbContext, world.AppUserId, Today, CancellationToken.None);

        Assert.NotNull(block);
        Assert.Equal("Pharmacy.CredentialSuspended", block!.Code);
    }

    [Fact]
    public async Task EmploymentEndingWithdrawsPharmacyWork_AndReplayingTheEventChangesNothing()
    {
        var world = await BuildAsync(CredentialVerificationStatus.Verified, new DateOnly(2027, 1, 1));

        var handler = new EmployeeTerminatedPharmacyHandler(_fixture.DbContext, _inbox, _clock);
        var notification = new DomainEventNotification<EmployeeTerminatedDomainEvent>(
            new EmployeeTerminatedDomainEvent(world.EmployeeId, EmploymentStatus.Active));

        await handler.Handle(notification, CancellationToken.None);
        await _fixture.DbContext.SaveChangesAsync();

        await handler.Handle(notification, CancellationToken.None);
        await _fixture.DbContext.SaveChangesAsync();

        _fixture.DbContext.ChangeTracker.Clear();

        var suspension = await _fixture.DbContext.PharmacyPermissionSuspensions.AsNoTracking().SingleAsync();
        Assert.Equal(PharmacySuspensionReason.EmploymentEnded, suspension.Reason);

        var block = await PharmacyCredentialGate.CheckAsync(
            _fixture.DbContext, world.AppUserId, Today, CancellationToken.None);

        Assert.NotNull(block);
        Assert.Contains("employment ended", block!.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task LiftingTheSuspensionLetsThemWorkAgain()
    {
        var world = await BuildAsync(CredentialVerificationStatus.Verified, new DateOnly(2027, 1, 1));

        var raised = await new SuspendPharmacyUserCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new SuspendPharmacyUserCommand(world.AppUserId, "Under investigation."), CancellationToken.None);

        Assert.True(raised.IsSuccess, raised.IsFailure ? raised.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.NotNull(await PharmacyCredentialGate.CheckAsync(
            _fixture.DbContext, world.AppUserId, Today, CancellationToken.None));

        var lifted = await new LiftPharmacySuspensionCommandHandler(
                _fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(new LiftPharmacySuspensionCommand(raised.Value, "Investigation closed, no finding."),
                CancellationToken.None);

        Assert.True(lifted.IsSuccess, lifted.IsFailure ? lifted.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Null(await PharmacyCredentialGate.CheckAsync(
            _fixture.DbContext, world.AppUserId, Today, CancellationToken.None));
    }

    // ---- Fixture -----------------------------------------------------------------------------------

    private sealed record World(Guid AppUserId, Guid EmployeeId, Guid CredentialId);

    private async Task<Guid> UserAsync(string username)
    {
        var user = AppUser.Create(
            username, "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create(username + "@example.test"));

        _fixture.DbContext.AppUsers.Add(user);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return user.Id;
    }

    private async Task<World> BuildAsync(
        CredentialVerificationStatus status,
        DateOnly expiry,
        CredentialCategory category = CredentialCategory.ProfessionalLicense)
    {
        var db = _fixture.DbContext;
        var appUserId = await UserAsync("pharmacist");
        _currentUser.UserId = appUserId;

        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Pharmacy");
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "Pharmacy", OrgUnitType.Department);
        var job = Job.Create("PHARM", "Pharmacist", jobFamily.Id);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);

        var employee = Employee.Create(
            "EMP-001", PersonName.Create("Pat", "Pharm"), Gender.Female, new DateOnly(1985, 4, 2),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        employee.LinkAppUser(appUserId);

        db.AddRange(organization, facility, jobFamily, orgUnit, job, position, employee);
        await db.SaveChangesAsync();

        var credential = Credential.Create(
            employee.Id, category, "LIC-12345", "National Pharmacy Board", null,
            new DateOnly(2020, 1, 1), expiry, null, null);

        // Drive it to the state under test through the entity's own transitions where it has them,
        // so the fixture cannot set a combination the domain would never produce.
        if (status is not CredentialVerificationStatus.Draft)
        {
            credential.SubmitForVerification();

            if (status is CredentialVerificationStatus.Verified or CredentialVerificationStatus.Expiring
                or CredentialVerificationStatus.Expired or CredentialVerificationStatus.Suspended)
            {
                credential.MarkVerified("Registrar", _clock.UtcNow, "Register lookup", "board.example", true);
            }

            if (status is CredentialVerificationStatus.Rejected)
                credential.MarkRejected();

            if (status is CredentialVerificationStatus.Suspended)
                credential.Suspend();
        }

        db.Credentials.Add(credential);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World(appUserId, employee.Id, credential.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
