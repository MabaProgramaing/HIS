using GreenLand.Application.Features.Emr.Referrals.Commands.AcceptReferral;
using GreenLand.Application.Features.Emr.Referrals.Commands.CancelReferral;
using GreenLand.Application.Features.Emr.Referrals.Commands.CompleteReferral;
using GreenLand.Application.Features.Emr.Referrals.Commands.CreateReferral;
using GreenLand.Application.Features.Emr.Referrals.Commands.DeclineReferral;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Referrals;

public class ReferralCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _encounterId;
    private readonly Guid _providerId;

    public ReferralCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);
        _encounterId = encounter.Id;

        var provider = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Khalil"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(provider);
        _providerId = provider.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateReferralCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = _providerId }, new FakeDateTimeProvider());

    private async Task<Guid> CreateReferralAsync()
    {
        var result = await CreateHandler().Handle(
            new CreateReferralCommand(
                _patientId, _encounterId, "Cardiology", "Evaluate for arrhythmia", OrderPriority.Routine,
                ReferralType.External, ReferralDirection.Outgoing, null, null, null),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    [Fact]
    public async Task Create_WithValidRequest_CreatesReferral()
    {
        var referralId = await CreateReferralAsync();

        var referral = await _fixture.DbContext.Referrals.FindAsync(referralId);
        Assert.NotNull(referral);
        Assert.Equal(ReferralStatus.Pending, referral!.Status);
        Assert.Equal(_providerId, referral.ReferringProviderId);
    }

    [Fact]
    public async Task Create_WithUnknownEncounter_FailsValidation()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            new CreateReferralCommand(
                _patientId, Guid.NewGuid(), "Cardiology", "Reason", OrderPriority.Routine,
                ReferralType.External, ReferralDirection.Outgoing, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Referral.InvalidEncounter", result.FirstError.Code);
    }

    [Fact]
    public async Task Accept_ThenComplete_Succeeds()
    {
        var referralId = await CreateReferralAsync();

        var acceptHandler = new AcceptReferralCommandHandler(_fixture.UnitOfWork);
        await acceptHandler.Handle(new AcceptReferralCommand(referralId, _providerId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var completeHandler = new CompleteReferralCommandHandler(_fixture.UnitOfWork);
        var result = await completeHandler.Handle(new CompleteReferralCommand(referralId, "Patient seen, started treatment"), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var referral = await _fixture.DbContext.Referrals.FindAsync(referralId);
        Assert.Equal(ReferralStatus.Completed, referral!.Status);
        Assert.Equal("Patient seen, started treatment", referral.Outcome);
    }

    [Fact]
    public async Task Decline_SetsStatusDeclined()
    {
        var referralId = await CreateReferralAsync();

        var handler = new DeclineReferralCommandHandler(_fixture.UnitOfWork);
        var result = await handler.Handle(new DeclineReferralCommand(referralId, "Not accepting new patients"), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var referral = await _fixture.DbContext.Referrals.FindAsync(referralId);
        Assert.Equal(ReferralStatus.Declined, referral!.Status);
    }

    [Fact]
    public async Task Cancel_AfterCompleted_FailsConflict()
    {
        var referralId = await CreateReferralAsync();

        var completeHandler = new CompleteReferralCommandHandler(_fixture.UnitOfWork);
        await completeHandler.Handle(new CompleteReferralCommand(referralId, "Done"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var cancelHandler = new CancelReferralCommandHandler(_fixture.UnitOfWork);
        var result = await cancelHandler.Handle(new CancelReferralCommand(referralId, "too late"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Referral.InvalidStatus", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
