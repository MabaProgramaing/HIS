using GreenLand.Application.Features.Emr.Referrals.Queries.GetPendingReferralWorklist;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Referrals;

public class GetPendingReferralWorklistQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    public GetPendingReferralWorklistQueryHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Visit", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);

        var provider = AppUser.Create("dr.rana", "hash", PersonName.Create("Rana", "Nasser"), ContactInfo.Create("rana@example.com"));
        _fixture.DbContext.AppUsers.Add(provider);

        var newerPending = Referral.Create(
            patient.Id, encounter.Id, provider.Id, "Cardiology", "Murmur", OrderPriority.Routine,
            ReferralType.Internal, ReferralDirection.Outgoing, new DateTimeOffset(2026, 8, 26, 9, 0, 0, TimeSpan.Zero));
        var olderPending = Referral.Create(
            patient.Id, encounter.Id, provider.Id, "Nephrology", "CKD staging", OrderPriority.Urgent,
            ReferralType.Internal, ReferralDirection.Outgoing, new DateTimeOffset(2026, 8, 24, 9, 0, 0, TimeSpan.Zero));
        var accepted = Referral.Create(
            patient.Id, encounter.Id, provider.Id, "Dermatology", "Rash", OrderPriority.Routine,
            ReferralType.Internal, ReferralDirection.Outgoing, new DateTimeOffset(2026, 8, 25, 9, 0, 0, TimeSpan.Zero));
        accepted.Accept(provider.Id);

        _fixture.DbContext.Referrals.AddRange(newerPending, olderPending, accepted);

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_ListsOnlyPendingReferralsOldestFirstWithPatientIdentity()
    {
        var handler = new GetPendingReferralWorklistQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new GetPendingReferralWorklistQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal("Nephrology", result.Value[0].Specialty);
        Assert.Equal("Cardiology", result.Value[1].Specialty);
        Assert.Equal("Amina", result.Value[0].PatientFirstName);
        Assert.Equal("Urgent", result.Value[0].Urgency);
    }

    public void Dispose() => _fixture.Dispose();
}
