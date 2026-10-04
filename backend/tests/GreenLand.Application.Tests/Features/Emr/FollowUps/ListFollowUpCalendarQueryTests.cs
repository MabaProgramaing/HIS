using GreenLand.Application.Features.Emr.FollowUps.Queries;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.FollowUps;

public class ListFollowUpCalendarQueryTests : IDisposable
{
    private static readonly DateOnly Monday = new(2026, 10, 5);

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _providerId;
    private readonly Guid _otherProviderId;

    public ListFollowUpCalendarQueryTests()
    {
        // The responsible provider is a foreign key to a real user account.
        var provider = AppUser.Create("dr.rana", "hash", PersonName.Create("Rana", "Saleh"), ContactInfo.Create("rana@example.com"));
        var otherProvider = AppUser.Create("dr.yousef", "hash", PersonName.Create("Yousef", "Amer"), ContactInfo.Create("yousef@example.com"));
        _fixture.DbContext.AppUsers.AddRange(provider, otherProvider);
        _providerId = provider.Id;
        _otherProviderId = otherProvider.Id;

        var amina = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        var omar = Patient.Create(PersonName.Create("Omar", "Khalil"), new DateOnly(1985, 5, 5), BiologicalSex.Male);
        _fixture.DbContext.Patients.AddRange(amina, omar);

        _fixture.DbContext.FollowUps.AddRange(
            FollowUp.Create(amina.Id, "Orthopedics", Monday.AddDays(2), responsibleProviderId: _providerId, reason: "Knee review"),
            FollowUp.Create(omar.Id, "Physiotherapy", Monday, responsibleProviderId: _otherProviderId),
            FollowUp.Create(omar.Id, "Orthopedics", Monday.AddDays(2), responsibleProviderId: _providerId),
            // Outside the week: must not appear.
            FollowUp.Create(amina.Id, "Orthopedics", Monday.AddDays(-1)),
            FollowUp.Create(amina.Id, "Orthopedics", Monday.AddDays(7)));

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_ReturnsTheWindowOnly_OrderedByDayThenPatient()
    {
        var handler = new ListFollowUpCalendarQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new ListFollowUpCalendarQuery(Monday, Monday.AddDays(6)), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Collection(
            result.Value,
            first => Assert.Equal((Monday, "Khalil"), (first.RecommendedDate, first.PatientLastName)),
            second => Assert.Equal((Monday.AddDays(2), "Haddad"), (second.RecommendedDate, second.PatientLastName)),
            third => Assert.Equal((Monday.AddDays(2), "Khalil"), (third.RecommendedDate, third.PatientLastName)));
        Assert.All(result.Value, item => Assert.False(string.IsNullOrEmpty(item.PatientMrn)));
    }

    [Fact]
    public async Task Handle_WithAProvider_ReturnsOnlyThatProvidersFollowUps()
    {
        var handler = new ListFollowUpCalendarQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(
            new ListFollowUpCalendarQuery(Monday, Monday.AddDays(6), _providerId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        Assert.All(result.Value, item => Assert.Equal(_providerId, item.ResponsibleProviderId));
    }

    [Theory]
    [InlineData(0, -1, false)]   // end before start
    [InlineData(0, 62, true)]    // the widest allowed window
    [InlineData(0, 63, false)]   // one day too wide
    public void Validator_BoundsTheWindow(int fromOffset, int toOffset, bool valid)
    {
        var validator = new ListFollowUpCalendarQueryValidator();

        var outcome = validator.Validate(new ListFollowUpCalendarQuery(Monday.AddDays(fromOffset), Monday.AddDays(toOffset)));

        Assert.Equal(valid, outcome.IsValid);
    }

    public void Dispose() => _fixture.Dispose();
}
