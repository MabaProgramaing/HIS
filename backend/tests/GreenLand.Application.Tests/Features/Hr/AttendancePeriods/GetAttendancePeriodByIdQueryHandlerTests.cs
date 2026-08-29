using GreenLand.Application.Features.Hr.AttendancePeriods.Queries.GetAttendancePeriodById;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.Features.Hr.AttendancePeriods;

public sealed class GetAttendancePeriodByIdQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private GetAttendancePeriodByIdQueryHandler CreateHandler() => new(_fixture.DbContext);

    [Fact]
    public async Task Handle_ExistingPeriod_ReturnsDtoWithFacilityName()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var period = AttendancePeriod.Create(facility.Id, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        _fixture.DbContext.AddRange(organization, facility, period);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetAttendancePeriodByIdQuery(period.Id), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.Equal("Main Hospital", result.Value.FacilityName);
        Assert.Equal("Open", result.Value.Status);
    }

    [Fact]
    public async Task Handle_NonExistentPeriod_Fails()
    {
        var result = await CreateHandler().Handle(new GetAttendancePeriodByIdQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("AttendancePeriod.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
