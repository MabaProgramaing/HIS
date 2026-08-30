using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Ess.Performance;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.Ess;

/// <summary>A self-assessment must only ever be the reviewed employee's own words -- this covers the
/// ownership check that keeps one employee from submitting a self-assessment against another employee's
/// review, mirroring the pattern already proven for <c>EssCancelMyLeaveRequestCommand</c>.</summary>
public sealed class EssSubmitMyPerformanceReviewSelfAssessmentCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));
    private readonly Guid _employeeId;
    private readonly Guid _otherEmployeeId;
    private readonly Guid _reviewerId;
    private readonly Guid _cycleId;

    public EssSubmitMyPerformanceReviewSelfAssessmentCommandHandlerTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();
        var otherPosition = Position.Create("POS2", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        otherPosition.MarkFilled();
        var reviewerPosition = Position.Create("POS-MGR", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        reviewerPosition.MarkFilled();

        var employee = Employee.Create(
            "EMP1", PersonName.Create("Test", "Employee"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);
        var otherEmployee = Employee.Create(
            "EMP2", PersonName.Create("Other", "Employee"), Gender.Male, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, otherPosition.Id, 1.0m);
        var reviewer = Employee.Create(
            "MGR1", PersonName.Create("Test", "Manager"), Gender.Female, new DateOnly(1980, 1, 1),
            new DateOnly(2015, 1, 1), EmployeeType.FullTime, reviewerPosition.Id, 1.0m);

        var cycle = PerformanceReviewCycle.Create("2026 Annual", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), 40m, 30m, 20m, 10m);

        _fixture.DbContext.AddRange(
            organization, facility, jobFamily, job, orgUnit, position, otherPosition, reviewerPosition, employee, otherEmployee, reviewer, cycle);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _employeeId = employee.Id;
        _otherEmployeeId = otherEmployee.Id;
        _reviewerId = reviewer.Id;
        _cycleId = cycle.Id;
    }

    private sealed class FixedEmployeeResolver(Guid employeeId, IApplicationDbContext dbContext) : ICurrentEmployeeResolver
    {
        public async Task<Result<Employee>> ResolveCurrentEmployeeAsync(CancellationToken cancellationToken)
        {
            var employee = await dbContext.Employees.FindAsync([employeeId], cancellationToken);
            return Result.Success(employee!);
        }

        public Task<Result<ManagerTeamContext>> ResolveManagerTeamAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException("Not needed for this ESS command.");
    }

    private Guid CreateReviewAwaitingSelfReview(Guid employeeId)
    {
        var review = PerformanceReview.Create(employeeId, _cycleId, _reviewerId, PerformanceReviewType.Annual, new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        review.Start();

        _fixture.DbContext.PerformanceReviews.Add(review);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return review.Id;
    }

    private EssSubmitMyPerformanceReviewSelfAssessmentCommandHandler CreateHandler(Guid callingEmployeeId) =>
        new(new FixedEmployeeResolver(callingEmployeeId, _fixture.DbContext), _fixture.UnitOfWork, _clock);

    [Fact]
    public async Task Handle_OwnReview_Succeeds()
    {
        var reviewId = CreateReviewAwaitingSelfReview(_employeeId);

        var result = await CreateHandler(_employeeId).Handle(
            new EssSubmitMyPerformanceReviewSelfAssessmentCommand(reviewId, 4, 4, 4, 4, "My take"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var review = _fixture.DbContext.PerformanceReviews.Single(r => r.Id == reviewId);
        Assert.Equal(PerformanceReviewStatus.InProgress, review.Status);
    }

    [Fact]
    public async Task Handle_AnotherEmployeesReview_IsForbidden()
    {
        var reviewId = CreateReviewAwaitingSelfReview(_otherEmployeeId);

        var result = await CreateHandler(_employeeId).Handle(
            new EssSubmitMyPerformanceReviewSelfAssessmentCommand(reviewId, 4, 4, 4, 4, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Ess.NotYourReview", result.FirstError.Code);

        var review = _fixture.DbContext.PerformanceReviews.Single(r => r.Id == reviewId);
        Assert.Equal(PerformanceReviewStatus.SelfReview, review.Status);
    }

    public void Dispose() => _fixture.Dispose();
}
