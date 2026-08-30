using GreenLand.Application.Features.Hr.StaffDirectory.Queries.SearchStaffDirectory;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.StaffDirectory;

/// <summary>
/// P1 gap-analysis finding (spec §29): "Staff Directory and Organizational Views" was genuinely absent
/// from this codebase before this file. First test coverage this handler has ever had.
/// </summary>
public sealed class SearchStaffDirectoryQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _facilityId;
    private readonly Guid _orgUnitId;
    private readonly Guid _jobId;

    public SearchStaffDirectoryQueryHandlerTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;
        _orgUnitId = orgUnit.Id;
        _jobId = job.Id;
    }

    private SearchStaffDirectoryQueryHandler CreateHandler() => new(_fixture.DbContext);

    private (Guid FacilityId, Guid OrgUnitId, Guid JobId, Guid EmployeeId) SeedActiveEmployee(string employeeNumber, string firstName, string lastName, Guid? orgUnitId = null)
    {
        var effectiveOrgUnitId = orgUnitId ?? _orgUnitId;
        var position = Position.Create($"POS-{employeeNumber}", _jobId, _facilityId, effectiveOrgUnitId, PositionEmploymentType.FullTime);
        position.MarkFilled();

        var employee = Employee.Create(
            employeeNumber, PersonName.Create(firstName, lastName), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m, workEmail: $"{employeeNumber}@hospital.test");

        _fixture.DbContext.AddRange(position, employee);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return (_facilityId, effectiveOrgUnitId, _jobId, employee.Id);
    }

    [Fact]
    public async Task Handle_NoFilters_ReturnsActiveEmployeesOnly()
    {
        SeedActiveEmployee("DIR-001", "Sara", "Youssef");
        var inactiveEmployee = SeedActiveEmployee("DIR-002", "Omar", "Khalil");
        var employee = await _fixture.DbContext.Employees.FindAsync(inactiveEmployee.EmployeeId);
        employee!.Deactivate();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new SearchStaffDirectoryQuery(null, null, null, null, 1, 50), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.Single(result.Value.Items);
        Assert.Equal("DIR-001", result.Value.Items[0].EmployeeNumber);
    }

    [Fact]
    public async Task Handle_SearchByName_ReturnsMatchingEmployee()
    {
        SeedActiveEmployee("DIR-010", "Sara", "Youssef");
        SeedActiveEmployee("DIR-011", "Omar", "Khalil");

        var result = await CreateHandler().Handle(new SearchStaffDirectoryQuery("Youssef", null, null, null, 1, 50), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.Single(result.Value.Items);
        Assert.Equal("Sara Youssef", result.Value.Items[0].FullName);
    }

    [Fact]
    public async Task Handle_SearchByEmployeeNumber_ReturnsMatchingEmployee()
    {
        SeedActiveEmployee("DIR-020", "Sara", "Youssef");
        SeedActiveEmployee("DIR-021", "Omar", "Khalil");

        var result = await CreateHandler().Handle(new SearchStaffDirectoryQuery("DIR-021", null, null, null, 1, 50), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.Single(result.Value.Items);
        Assert.Equal("DIR-021", result.Value.Items[0].EmployeeNumber);
    }

    [Fact]
    public async Task Handle_FilterByOrgUnit_ReturnsOnlyThatUnit()
    {
        var otherOrgUnit = OrgUnit.Create(_facilityId, "OU2", "Radiology", OrgUnitType.Department);
        _fixture.DbContext.OrgUnits.Add(otherOrgUnit);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var first = SeedActiveEmployee("DIR-030", "Sara", "Youssef");
        SeedActiveEmployee("DIR-031", "Omar", "Khalil", otherOrgUnit.Id);

        var result = await CreateHandler().Handle(new SearchStaffDirectoryQuery(null, first.OrgUnitId, null, null, 1, 50), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.Single(result.Value.Items);
        Assert.Equal("DIR-030", result.Value.Items[0].EmployeeNumber);
    }

    [Fact]
    public async Task Handle_ReturnedEntry_NeverIncludesSensitiveFields()
    {
        SeedActiveEmployee("DIR-040", "Sara", "Youssef");

        var result = await CreateHandler().Handle(new SearchStaffDirectoryQuery(null, null, null, null, 1, 50), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        var entryType = result.Value.Items[0].GetType();
        Assert.DoesNotContain(entryType.GetProperties(), p => p.Name.Contains("Salary", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(entryType.GetProperties(), p => p.Name.Contains("National", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(entryType.GetProperties(), p => p.Name.Contains("Personal", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(entryType.GetProperties(), p => p.Name.Contains("Passport", StringComparison.OrdinalIgnoreCase));
    }

    public void Dispose() => _fixture.Dispose();
}
