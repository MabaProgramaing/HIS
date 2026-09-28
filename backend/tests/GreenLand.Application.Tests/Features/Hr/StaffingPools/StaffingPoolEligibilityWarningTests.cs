using GreenLand.Application.Features.Hr.BusinessRules;
using GreenLand.Application.Features.Hr.Credentials.Queries.GetJobCredentialRequirements;
using GreenLand.Application.Features.Hr.StaffingPools.DTOs;
using GreenLand.Application.Features.Hr.StaffingPools.Queries.ListEligibleForDepartment;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Hr.StaffingPools;

/// <summary>
/// The eligibility check answered "can they cover this department" and nothing else, so a nurse whose
/// licence lapsed in a fortnight was indistinguishable from one whose licence had years left -- the
/// planner found out when the roster they had already published started dropping shifts. Covers the
/// warning half of <see cref="ListEligibleForDepartmentQueryHandler"/>: what a member still holds today
/// and loses inside <see cref="ListEligibleForDepartmentQueryHandler.ExpiryLookaheadDays"/>.
/// </summary>
public sealed class StaffingPoolEligibilityWarningTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 3, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = DateOnly.FromDateTime(Now.UtcDateTime);

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(Now);
    private readonly Guid _poolId;
    private readonly Guid _orgUnitId;
    private readonly Guid _positionId;
    private readonly Guid _employeeId;
    private readonly Guid _competencyId;

    public StaffingPoolEligibilityWarningTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var position = Position.Create("POS-1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();

        var employee = Employee.Create(
            "POOL-1", PersonName.Create("Noura", "Khalid"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        var competency = Competency.Create("TRIAGE", "Triage", null, CompetencyType.Clinical);
        var pool = StaffingPool.Create("Float pool", null);

        _fixture.DbContext.AddRange(organization, facility, orgUnit, jobFamily, job, position, employee, competency, pool);
        _fixture.DbContext.SaveChanges();

        _fixture.DbContext.AddRange(
            StaffingPoolMember.Create(pool.Id, employee.Id, Now),
            StaffingPoolEligibleDepartment.Create(pool.Id, orgUnit.Id));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _poolId = pool.Id;
        _orgUnitId = orgUnit.Id;
        _positionId = position.Id;
        _employeeId = employee.Id;
        _competencyId = competency.Id;
    }

    [Fact]
    public async Task A_credential_lapsing_inside_the_window_warns_without_blocking()
    {
        RequireCredential(CredentialCategory.ProfessionalLicense);
        AddVerifiedCredential(CredentialCategory.ProfessionalLicense, Today.AddDays(12));

        var member = await CheckAsync();

        Assert.True(member.IsEligible);
        Assert.Empty(member.Gaps);
        var warning = Assert.Single(member.Warnings);
        Assert.Equal(StaffingPoolRequirementKind.Credential, warning.Kind);
        Assert.Equal(nameof(CredentialCategory.ProfessionalLicense), warning.Requirement);
        Assert.Equal(12, warning.DaysRemaining);
    }

    [Fact]
    public async Task A_credential_lapsing_beyond_the_window_says_nothing()
    {
        RequireCredential(CredentialCategory.ProfessionalLicense);
        AddVerifiedCredential(
            CredentialCategory.ProfessionalLicense,
            Today.AddDays(ListEligibleForDepartmentQueryHandler.ExpiryLookaheadDays + 1));

        var member = await CheckAsync();

        Assert.True(member.IsEligible);
        Assert.Empty(member.Warnings);
    }

    [Fact]
    public async Task A_credential_already_expired_is_a_gap_not_a_warning()
    {
        RequireCredential(CredentialCategory.ProfessionalLicense);
        AddVerifiedCredential(CredentialCategory.ProfessionalLicense, Today.AddDays(-1));

        var member = await CheckAsync();

        Assert.False(member.IsEligible);
        var gap = Assert.Single(member.Gaps);
        Assert.Equal(StaffingPoolRequirementKind.Credential, gap.Kind);
        Assert.Equal(nameof(CredentialCategory.ProfessionalLicense), gap.Requirement);
        Assert.Empty(member.Warnings);
    }

    [Fact]
    public async Task An_early_renewal_alongside_the_lapsing_one_warns_about_neither()
    {
        // The case a naive "does any valid credential expire soon" check gets wrong: the nurse has
        // already renewed, holds both, and nothing whatsoever is about to stop.
        RequireCredential(CredentialCategory.ProfessionalLicense);
        AddVerifiedCredential(CredentialCategory.ProfessionalLicense, Today.AddDays(12));
        AddVerifiedCredential(CredentialCategory.ProfessionalLicense, Today.AddDays(400));

        var member = await CheckAsync();

        Assert.True(member.IsEligible);
        Assert.Empty(member.Warnings);
    }

    [Fact]
    public async Task A_credential_that_never_expires_never_warns()
    {
        RequireCredential(CredentialCategory.ProfessionalLicense);
        AddVerifiedCredential(CredentialCategory.ProfessionalLicense, expiryDate: null);

        var member = await CheckAsync();

        Assert.True(member.IsEligible);
        Assert.Empty(member.Warnings);
    }

    [Fact]
    public async Task A_competency_lapsing_inside_the_window_warns_under_its_own_name()
    {
        RequireCompetency();
        AssessCompetency(Today.AddDays(5));

        var member = await CheckAsync();

        Assert.True(member.IsEligible);
        var warning = Assert.Single(member.Warnings);
        Assert.Equal(StaffingPoolRequirementKind.Competency, warning.Kind);
        Assert.Equal("Triage", warning.Requirement);
        Assert.Equal(5, warning.DaysRemaining);
    }

    [Fact]
    public async Task A_competency_lapsing_today_warns_with_no_days_left_rather_than_a_negative_count()
    {
        RequireCompetency();
        AssessCompetency(Today);

        var member = await CheckAsync();

        Assert.True(member.IsEligible);
        Assert.Equal(0, Assert.Single(member.Warnings).DaysRemaining);
    }

    [Fact]
    public async Task The_soonest_to_lapse_is_reported_first()
    {
        RequireCompetency();
        AssessCompetency(Today.AddDays(20));
        RequireCredential(CredentialCategory.ProfessionalLicense);
        AddVerifiedCredential(CredentialCategory.ProfessionalLicense, Today.AddDays(3));

        var member = await CheckAsync();

        Assert.Equal(
            [StaffingPoolRequirementKind.Credential, StaffingPoolRequirementKind.Competency],
            member.Warnings.Select(w => w.Kind));
    }

    private async Task<StaffingPoolEligibilityMemberDto> CheckAsync()
    {
        var handler = new ListEligibleForDepartmentQueryHandler(
            _fixture.DbContext,
            new BusinessRuleEvaluationService(_fixture.DbContext, NullLogger<BusinessRuleEvaluationService>.Instance),
            _clock);

        var result = await handler.Handle(new ListEligibleForDepartmentQuery(_poolId, _orgUnitId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        return Assert.Single(result.Value.Members);
    }

    private void RequireCompetency()
    {
        _fixture.DbContext.PositionCompetencies.Add(
            PositionCompetency.Create(_positionId, _competencyId, isMandatory: true, CompetencyLevel.Intermediate));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private void AssessCompetency(DateOnly? expiryDate)
    {
        var record = EmployeeCompetency.Create(_employeeId, _competencyId);
        record.ApplyAssessment(CompetencyAssessmentResult.Competent, CompetencyLevel.Intermediate, Now, expiryDate, null);

        _fixture.DbContext.EmployeeCompetencies.Add(record);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private void RequireCredential(CredentialCategory category)
    {
        var rule = BusinessRuleDefinition.Create(
            $"REQ-{Guid.NewGuid():N}", "Requires credential", GetJobCredentialRequirementsQueryHandler.RuleCategory,
            """{"field": "Job.Code", "operator": "Equals", "value": "ICU-RN"}""",
            $$"""[{"actionType": "RequireCredentialType", "value": "{{category}}"}]""",
            priority: 1, effectiveFrom: new DateOnly(2020, 1, 1), effectiveTo: null);
        rule.Activate();

        _fixture.DbContext.BusinessRuleDefinitions.Add(rule);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private void AddVerifiedCredential(CredentialCategory category, DateOnly? expiryDate)
    {
        var credential = Credential.Create(
            _employeeId, category, $"LIC-{Guid.NewGuid():N}", "Ministry of Health", null,
            new DateOnly(2020, 1, 1), expiryDate, null, null);
        credential.SubmitForVerification();
        credential.MarkVerified("QA Officer", Now, "Manual", "Registry", true);

        _fixture.DbContext.Credentials.Add(credential);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    public void Dispose() => _fixture.Dispose();
}
