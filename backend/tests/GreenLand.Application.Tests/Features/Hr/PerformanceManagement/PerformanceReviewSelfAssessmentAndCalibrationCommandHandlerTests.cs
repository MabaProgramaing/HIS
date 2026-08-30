using GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.CompleteReviewCalibration;
using GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.SkipSelfAssessment;
using GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.SubmitSelfAssessment;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.PerformanceManagement;

/// <summary>Spec §19.1's self-review and calibration stages, both made real blocking gates on
/// <see cref="PerformanceReview"/>'s lifecycle rather than optional side annotations (a review cannot reach
/// <see cref="PerformanceReviewStatus.Submitted"/>/<see cref="PerformanceReviewStatus.Acknowledged"/> without
/// passing through <see cref="PerformanceReviewStatus.SelfReview"/> and <see cref="PerformanceReviewStatus.Calibration"/>
/// first). The state-machine rules themselves are covered by <c>PerformanceReviewTests</c> (Domain layer);
/// this file covers the handler-level not-found/wrong-status plumbing around them.</summary>
public sealed class PerformanceReviewSelfAssessmentAndCalibrationCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));
    private readonly Guid _employeeId;
    private readonly Guid _reviewerId;
    private readonly Guid _cycleId;

    public PerformanceReviewSelfAssessmentAndCalibrationCommandHandlerTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();
        var reviewerPosition = Position.Create("POS-MGR", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        reviewerPosition.MarkFilled();

        var employee = Employee.Create(
            "EMP1", PersonName.Create("Test", "Employee"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);
        var reviewer = Employee.Create(
            "MGR1", PersonName.Create("Test", "Manager"), Gender.Female, new DateOnly(1980, 1, 1),
            new DateOnly(2015, 1, 1), EmployeeType.FullTime, reviewerPosition.Id, 1.0m);

        var cycle = PerformanceReviewCycle.Create("2026 Annual", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), 40m, 30m, 20m, 10m);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, reviewerPosition, employee, reviewer, cycle);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _employeeId = employee.Id;
        _reviewerId = reviewer.Id;
        _cycleId = cycle.Id;
    }

    private Guid CreateReview(PerformanceReviewStatus atStatus)
    {
        var review = PerformanceReview.Create(_employeeId, _cycleId, _reviewerId, PerformanceReviewType.Annual, new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));

        if (atStatus != PerformanceReviewStatus.Draft)
            review.Start();

        if (atStatus is PerformanceReviewStatus.InProgress or PerformanceReviewStatus.Calibration)
            review.SkipSelfAssessment();

        if (atStatus == PerformanceReviewStatus.Calibration)
        {
            review.RecordScores(4, 4, 4, 4, null);
            review.Submit(40m, 30m, 20m, 10m, _clock.UtcNow);
        }

        _fixture.DbContext.PerformanceReviews.Add(review);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return review.Id;
    }

    [Fact]
    public async Task SubmitSelfAssessment_FromSelfReview_MovesToInProgress()
    {
        var reviewId = CreateReview(PerformanceReviewStatus.SelfReview);
        var handler = new SubmitSelfAssessmentCommandHandler(_fixture.UnitOfWork, _clock);

        var result = await handler.Handle(new SubmitSelfAssessmentCommand(reviewId, 4, 4, 4, 4, "My take"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var review = _fixture.DbContext.PerformanceReviews.Single(r => r.Id == reviewId);
        Assert.Equal(PerformanceReviewStatus.InProgress, review.Status);
        Assert.Equal("My take", review.SelfAssessmentComments);
    }

    [Fact]
    public async Task SubmitSelfAssessment_WhenNotAwaitingSelfReview_Fails()
    {
        var reviewId = CreateReview(PerformanceReviewStatus.Draft);
        var handler = new SubmitSelfAssessmentCommandHandler(_fixture.UnitOfWork, _clock);

        var result = await handler.Handle(new SubmitSelfAssessmentCommand(reviewId, 4, 4, 4, 4, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PerformanceReview.NotAwaitingSelfReview", result.FirstError.Code);
    }

    [Fact]
    public async Task SkipSelfAssessment_FromSelfReview_MovesToInProgress()
    {
        var reviewId = CreateReview(PerformanceReviewStatus.SelfReview);
        var handler = new SkipSelfAssessmentCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new SkipSelfAssessmentCommand(reviewId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var review = _fixture.DbContext.PerformanceReviews.Single(r => r.Id == reviewId);
        Assert.Equal(PerformanceReviewStatus.InProgress, review.Status);
        Assert.True(review.SelfAssessmentSkipped);
    }

    [Fact]
    public async Task CompleteReviewCalibration_FromCalibration_MovesToSubmitted()
    {
        var reviewId = CreateReview(PerformanceReviewStatus.Calibration);
        var handler = new CompleteReviewCalibrationCommandHandler(_fixture.UnitOfWork, _clock);

        var result = await handler.Handle(new CompleteReviewCalibrationCommand(reviewId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var review = _fixture.DbContext.PerformanceReviews.Single(r => r.Id == reviewId);
        Assert.Equal(PerformanceReviewStatus.Submitted, review.Status);
        Assert.Equal(_clock.UtcNow, review.CalibrationCompletedAt);
    }

    [Fact]
    public async Task CompleteReviewCalibration_WhenNotAwaitingCalibration_Fails()
    {
        var reviewId = CreateReview(PerformanceReviewStatus.InProgress);
        var handler = new CompleteReviewCalibrationCommandHandler(_fixture.UnitOfWork, _clock);

        var result = await handler.Handle(new CompleteReviewCalibrationCommand(reviewId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PerformanceReview.NotAwaitingCalibration", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
