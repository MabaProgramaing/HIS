using GreenLand.Application.Features.Hr.AttendancePeriods.Commands.CreateAttendancePeriod;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.Features.Hr.AttendancePeriods;

/// <summary>
/// P1 gap-analysis finding (spec §13.5): no AttendancePeriod state machine existed at all before this.
/// First test coverage this handler has ever had.
/// </summary>
public sealed class CreateAttendancePeriodCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _facilityId;

    public CreateAttendancePeriodCommandHandlerTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        _fixture.DbContext.AddRange(organization, facility);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;
    }

    private CreateAttendancePeriodCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidRequest_CreatesOpenPeriod()
    {
        var command = new CreateAttendancePeriodCommand(_facilityId, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        var period = _fixture.DbContext.AttendancePeriods.Single(p => p.Id == result.Value);
        Assert.Equal(AttendancePeriodStatus.Open, period.Status);
    }

    [Fact]
    public async Task Handle_NonExistentFacility_Fails()
    {
        var command = new CreateAttendancePeriodCommand(Guid.NewGuid(), new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("AttendancePeriod.InvalidFacility", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_OverlappingExistingPeriod_Fails()
    {
        var first = new CreateAttendancePeriodCommand(_facilityId, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        Assert.True((await CreateHandler().Handle(first, CancellationToken.None)).IsSuccess);

        var overlapping = new CreateAttendancePeriodCommand(_facilityId, new DateOnly(2026, 3, 15), new DateOnly(2026, 4, 15));

        var result = await CreateHandler().Handle(overlapping, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("AttendancePeriod.Overlaps", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_BackToBackNonOverlappingPeriod_Succeeds()
    {
        var first = new CreateAttendancePeriodCommand(_facilityId, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        Assert.True((await CreateHandler().Handle(first, CancellationToken.None)).IsSuccess);

        var backToBack = new CreateAttendancePeriodCommand(_facilityId, new DateOnly(2026, 4, 1), new DateOnly(2026, 4, 30));

        var result = await CreateHandler().Handle(backToBack, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
    }

    public void Dispose() => _fixture.Dispose();
}
