using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Ess.Performance;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.Ess;

/// <summary>
/// P1 gap-analysis finding: manager comments/scores on a <see cref="PerformanceReview"/> had no
/// role/stage-based visibility restriction -- an employee viewing their own review via ESS saw the
/// manager's still-editable draft scores and comments before the manager ever submitted the review.
/// Confirmed via grep to have had zero test coverage before this file.
/// </summary>
public sealed class EssListMyPerformanceReviewsQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _employeeId;
    private readonly Guid _reviewerId;
    private readonly Guid _cycleId;

    public EssListMyPerformanceReviewsQueryHandlerTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create("POS-PR", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();
        var reviewerPosition = Position.Create("POS-PR-MGR", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        reviewerPosition.MarkFilled();

        var employee = Employee.Create(
            "PR-EMP", PersonName.Create("Test", "Employee"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);
        var reviewer = Employee.Create(
            "PR-MGR", PersonName.Create("Test", "Manager"), Gender.Female, new DateOnly(1980, 1, 1),
            new DateOnly(2015, 1, 1), EmployeeType.FullTime, reviewerPosition.Id, 1.0m);

        var cycle = PerformanceReviewCycle.Create("2026 Annual", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), 40m, 30m, 20m, 10m);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, reviewerPosition, employee, reviewer, cycle);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _employeeId = employee.Id;
        _reviewerId = reviewer.Id;
        _cycleId = cycle.Id;
    }

    private sealed class FixedEmployeeResolver(Guid employeeId, IApplicationDbContext dbContext)
        : ICurrentEmployeeResolver
    {
        public async Task<Result<Employee>> ResolveCurrentEmployeeAsync(CancellationToken cancellationToken)
        {
            var employee = await dbContext.Employees.FindAsync([employeeId], cancellationToken);
            return Result.Success(employee!);
        }

        public Task<Result<ManagerTeamContext>> ResolveManagerTeamAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException("Not needed for this ESS query.");
    }

    private EssListMyPerformanceReviewsQueryHandler CreateHandler() =>
        new(new FixedEmployeeResolver(_employeeId, _fixture.DbContext), _fixture.DbContext);

    private PerformanceReview CreateReviewInProgressWithScores()
    {
        var review = PerformanceReview.Create(_employeeId, _cycleId, _reviewerId, PerformanceReviewType.Annual, new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        review.Start();
        review.SkipSelfAssessment();
        review.RecordScores(4.5m, 4.0m, 3.5m, 5.0m, "Confidential draft note -- not ready for the employee yet.");

        _fixture.DbContext.PerformanceReviews.Add(review);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return review;
    }

    [Fact]
    public async Task Handle_ReviewInProgress_MasksScoresAndManagerComments()
    {
        CreateReviewInProgressWithScores();

        var result = await CreateHandler().Handle(new EssListMyPerformanceReviewsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var review = Assert.Single(result.Value.Items);
        Assert.Equal("InProgress", review.Status);
        Assert.Null(review.GoalsScore);
        Assert.Null(review.CompetenciesScore);
        Assert.Null(review.BehaviorScore);
        Assert.Null(review.AttendanceScore);
        Assert.Null(review.OverallScore);
        Assert.Null(review.ManagerComments);
    }

    [Fact]
    public async Task Handle_ReviewInCalibrationAfterSubmit_RevealsScoresAndManagerComments()
    {
        var review = CreateReviewInProgressWithScores();
        var tracked = _fixture.DbContext.PerformanceReviews.Single(r => r.Id == review.Id);
        tracked.Submit(40m, 30m, 20m, 10m, DateTimeOffset.UtcNow);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new EssListMyPerformanceReviewsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var reviewDto = Assert.Single(result.Value.Items);
        Assert.Equal("Calibration", reviewDto.Status);
        Assert.NotNull(reviewDto.OverallScore);
        Assert.NotNull(reviewDto.ManagerComments);
        Assert.Equal(4.5m, reviewDto.GoalsScore);
    }

    public void Dispose() => _fixture.Dispose();
}
