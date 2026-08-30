using GreenLand.Application.Features.Hr.Offboarding;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.Offboarding;

/// <summary>
/// Spec §130 "End-of-Service" -- <see cref="FinalSettlementCalculator.ComputeAsync"/> resolves an active
/// facility-specific <see cref="EndOfServicePolicy"/> first, then an active company-wide one, then falls
/// back to the original hardcoded <see cref="FinalSettlementCalculator.EndOfServiceDaysPerYear"/> (21m) only
/// when neither exists -- preserving today's exact result for an unconfigured environment. Every employee
/// below shares the same base salary, hire date, and last working date, so the three benefit amounts differ
/// by exactly the configured DaysPerYear ratio (30 / 25 / 21), isolating the policy-resolution logic from
/// everything else the calculator computes.
/// </summary>
public sealed class FinalSettlementCalculatorTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private static readonly DateOnly HireDate = new(2023, 3, 31);
    private static readonly DateOnly LastWorkingDate = new(2026, 3, 31);
    private const decimal BaseSalary = 3100m;

    private readonly Guid _organizationId;
    private readonly Guid _jobId;
    private readonly Guid _orgUnitId;

    public FinalSettlementCalculatorTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);

        _fixture.DbContext.AddRange(organization, jobFamily, job);
        _fixture.DbContext.SaveChanges();

        _organizationId = organization.Id;
        _jobId = job.Id;

        // OrgUnit needs a facility, so it's created against the first facility below and reused for all --
        // OrgUnit isn't itself under test here.
        var facilityForOrgUnit = Facility.Create(_organizationId, "OU-FAC", "OrgUnit Host Facility", FacilityType.Hospital);
        var orgUnit = OrgUnit.Create(facilityForOrgUnit.Id, "OU1", "ICU", OrgUnitType.Department);
        _fixture.DbContext.AddRange(facilityForOrgUnit, orgUnit);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _orgUnitId = orgUnit.Id;
    }

    private async Task<Employee> CreateEmployeeInFacilityAsync(string code, Guid facilityId)
    {
        var position = Position.Create($"POS-{code}", _jobId, facilityId, _orgUnitId, PositionEmploymentType.FullTime);
        position.MarkFilled();

        var employee = Employee.Create(
            code, PersonName.Create("Test", code), Gender.Female, new DateOnly(1990, 1, 1),
            HireDate, EmployeeType.FullTime, position.Id, 1.0m);

        var contract = EmploymentContract.Create(
            $"CTR-{code}", employee.Id, position.Id, ContractType.Permanent, HireDate, null,
            null, null, BaseSalary, null, null, null);
        contract.Activate();

        _fixture.DbContext.AddRange(position, employee, contract);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return employee;
    }

    [Fact]
    public async Task ComputeAsync_WithFacilitySpecificPolicy_UsesItsDaysPerYear()
    {
        var facility = Facility.Create(_organizationId, "FAC-A", "Facility A", FacilityType.Hospital);
        _fixture.DbContext.Facilities.Add(facility);
        _fixture.DbContext.EndOfServicePolicies.Add(EndOfServicePolicy.Create(facility.Id, new DateOnly(2000, 1, 1), 30m));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var employee = await CreateEmployeeInFacilityAsync("FACSPEC", facility.Id);

        var result = await FinalSettlementCalculator.ComputeAsync(_fixture.DbContext, employee, LastWorkingDate, CancellationToken.None);

        Assert.Equal(3, result.CompletedYearsOfService);
        Assert.Equal(9000m, result.EndOfServiceBenefit); // 3 years * 30 days/year * 100.00 daily rate
    }

    [Fact]
    public async Task ComputeAsync_WithNoFacilityPolicyButCompanyWidePolicy_UsesCompanyWideDaysPerYear()
    {
        var facility = Facility.Create(_organizationId, "FAC-B", "Facility B", FacilityType.Hospital);
        _fixture.DbContext.Facilities.Add(facility);
        _fixture.DbContext.EndOfServicePolicies.Add(EndOfServicePolicy.Create(null, new DateOnly(2000, 1, 1), 25m));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var employee = await CreateEmployeeInFacilityAsync("COMPWIDE", facility.Id);

        var result = await FinalSettlementCalculator.ComputeAsync(_fixture.DbContext, employee, LastWorkingDate, CancellationToken.None);

        Assert.Equal(3, result.CompletedYearsOfService);
        Assert.Equal(7500m, result.EndOfServiceBenefit); // 3 years * 25 days/year * 100.00 daily rate
    }

    [Fact]
    public async Task ComputeAsync_WithNoPolicyAnywhere_FallsBackToOriginalDefault()
    {
        var facility = Facility.Create(_organizationId, "FAC-C", "Facility C", FacilityType.Hospital);
        _fixture.DbContext.Facilities.Add(facility);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var employee = await CreateEmployeeInFacilityAsync("NOPOLICY", facility.Id);

        var result = await FinalSettlementCalculator.ComputeAsync(_fixture.DbContext, employee, LastWorkingDate, CancellationToken.None);

        Assert.Equal(3, result.CompletedYearsOfService);
        Assert.Equal(6300m, result.EndOfServiceBenefit); // 3 years * 21 days/year (original default) * 100.00 daily rate
        Assert.Equal(FinalSettlementCalculator.EndOfServiceDaysPerYear, 21m);
    }

    [Fact]
    public async Task ComputeAsync_WithInactiveFacilityPolicy_FallsBackPastIt()
    {
        var facility = Facility.Create(_organizationId, "FAC-D", "Facility D", FacilityType.Hospital);
        _fixture.DbContext.Facilities.Add(facility);
        var inactivePolicy = EndOfServicePolicy.Create(facility.Id, new DateOnly(2000, 1, 1), 99m);
        inactivePolicy.Deactivate();
        _fixture.DbContext.EndOfServicePolicies.Add(inactivePolicy);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var employee = await CreateEmployeeInFacilityAsync("INACTIVE", facility.Id);

        var result = await FinalSettlementCalculator.ComputeAsync(_fixture.DbContext, employee, LastWorkingDate, CancellationToken.None);

        Assert.Equal(6300m, result.EndOfServiceBenefit); // inactive policy ignored -> falls all the way back to 21m default
    }

    /// <summary>P1 gap-analysis finding: policy versioning. A revision effective after this employee's own
    /// LastWorkingDate must never change the rate their settlement resolves to -- otherwise editing the
    /// policy today would silently rewrite a past employee's already-explainable settlement.</summary>
    [Fact]
    public async Task ComputeAsync_WithRevisionEffectiveAfterLastWorkingDate_StillUsesTheOlderRate()
    {
        var facility = Facility.Create(_organizationId, "FAC-E", "Facility E", FacilityType.Hospital);
        _fixture.DbContext.Facilities.Add(facility);
        _fixture.DbContext.EndOfServicePolicies.Add(EndOfServicePolicy.Create(facility.Id, new DateOnly(2000, 1, 1), 30m));
        // A revision that only takes effect the day after this employee's LastWorkingDate.
        _fixture.DbContext.EndOfServicePolicies.Add(EndOfServicePolicy.Create(facility.Id, LastWorkingDate.AddDays(1), 45m));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var employee = await CreateEmployeeInFacilityAsync("REVISED", facility.Id);

        var result = await FinalSettlementCalculator.ComputeAsync(_fixture.DbContext, employee, LastWorkingDate, CancellationToken.None);

        Assert.Equal(9000m, result.EndOfServiceBenefit); // still 3 years * 30 (the rate in effect on LastWorkingDate), not 45
    }

    public void Dispose() => _fixture.Dispose();
}
