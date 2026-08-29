using GreenLand.Application.Features.Hr.CareerDevelopment.Queries.GetCareerDevelopmentGapAnalysis;
using GreenLand.Application.Features.Hr.Competencies.Commands.LinkCompetencyToPosition;
using GreenLand.Application.Features.Hr.Competencies.Commands.RecordCompetencyAssessment;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.Competencies;

/// <summary>
/// P1 gap-analysis finding (docs/backend/HR/2026-08-28-hr-spec-gap-analysis-and-execution-plan.md): no
/// competency "level scale" (Novice/Intermediate/Expert) existed -- gap analysis was a binary
/// Competent/not check. Covers <see cref="LinkCompetencyToPositionCommandHandler"/>,
/// <see cref="RecordCompetencyAssessmentCommandHandler"/>, and
/// <see cref="GetCareerDevelopmentGapAnalysisQueryHandler"/> -- confirmed via grep to have had zero test
/// coverage before this file, for any of the three.
/// </summary>
public sealed class CompetencyLevelTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();
    private readonly Guid _employeeId;
    private readonly Guid _positionId;
    private readonly Guid _competencyId;

    public CompetencyLevelTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create("POS-COMP", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();

        var employee = Employee.Create(
            "COMP-LEVEL", PersonName.Create("Test", "CompetencyLevel"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        var competency = Competency.Create("VENT", "Ventilator Management", null, CompetencyType.Clinical);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, employee, competency);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _employeeId = employee.Id;
        _positionId = position.Id;
        _competencyId = competency.Id;
    }

    private async Task LinkRequiredAsync(CompetencyLevel requiredLevel, bool isMandatory = true)
    {
        var result = await new LinkCompetencyToPositionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new LinkCompetencyToPositionCommand(_positionId, _competencyId, isMandatory, requiredLevel), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    private async Task RecordAssessmentAsync(CompetencyAssessmentResult status, CompetencyLevel level)
    {
        var result = await new RecordCompetencyAssessmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock).Handle(
            new RecordCompetencyAssessmentCommand(
                _employeeId, _competencyId, _employeeId, new DateOnly(2026, 1, 1), "Observation", null, status, level, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task LinkCompetencyToPosition_RecordsTheRequiredLevel()
    {
        await LinkRequiredAsync(CompetencyLevel.Expert);

        var link = _fixture.DbContext.PositionCompetencies.Single(p => p.PositionId == _positionId && p.CompetencyId == _competencyId);
        Assert.Equal(CompetencyLevel.Expert, link.RequiredLevel);
    }

    [Fact]
    public async Task RecordCompetencyAssessment_RecordsTheLevelOnBothTheHistoryRowAndTheCurrentStateRow()
    {
        await RecordAssessmentAsync(CompetencyAssessmentResult.Competent, CompetencyLevel.Intermediate);

        var assessment = _fixture.DbContext.CompetencyAssessments.Single(a => a.EmployeeId == _employeeId && a.CompetencyId == _competencyId);
        Assert.Equal(CompetencyLevel.Intermediate, assessment.Level);

        var current = _fixture.DbContext.EmployeeCompetencies.Single(e => e.EmployeeId == _employeeId && e.CompetencyId == _competencyId);
        Assert.Equal(CompetencyLevel.Intermediate, current.AchievedLevel);
    }

    [Fact]
    public async Task GapAnalysis_CompetentButBelowTheRequiredLevel_IsStillAGap()
    {
        await LinkRequiredAsync(CompetencyLevel.Expert);
        await RecordAssessmentAsync(CompetencyAssessmentResult.Competent, CompetencyLevel.Novice);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new GetCareerDevelopmentGapAnalysisQueryHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new GetCareerDevelopmentGapAnalysisQuery(_employeeId, _positionId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var gap = Assert.Single(result.Value.Competencies);
        Assert.True(gap.IsGap);
        Assert.Equal("Expert", gap.RequiredLevel);
        Assert.Equal("Novice", gap.AchievedLevel);
    }

    [Fact]
    public async Task GapAnalysis_CompetentAtOrAboveTheRequiredLevel_IsNotAGap()
    {
        await LinkRequiredAsync(CompetencyLevel.Intermediate);
        await RecordAssessmentAsync(CompetencyAssessmentResult.Competent, CompetencyLevel.Expert);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new GetCareerDevelopmentGapAnalysisQueryHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new GetCareerDevelopmentGapAnalysisQuery(_employeeId, _positionId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var gap = Assert.Single(result.Value.Competencies);
        Assert.False(gap.IsGap);
    }

    [Fact]
    public async Task GapAnalysis_NeverAssessed_IsStillAGapForAMandatoryCompetency()
    {
        await LinkRequiredAsync(CompetencyLevel.Novice);

        var result = await new GetCareerDevelopmentGapAnalysisQueryHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new GetCareerDevelopmentGapAnalysisQuery(_employeeId, _positionId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var gap = Assert.Single(result.Value.Competencies);
        Assert.True(gap.IsGap);
        Assert.Equal("NotAssessed", gap.EmployeeStatus);
        Assert.Null(gap.AchievedLevel);
    }

    public void Dispose() => _fixture.Dispose();
}
