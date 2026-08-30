using GreenLand.Application.Features.Hr.Employees.Queries.FindDuplicateEmployees;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.Employees;

/// <summary>
/// P1 gap-analysis finding (docs/backend/HR/2026-08-28-hr-spec-gap-analysis-and-execution-plan.md):
/// no duplicate-detection existed for HR employees, despite the exact pattern already existing for
/// EMR patients (<c>Emr.Patients.FindDuplicateCandidatesQueryHandler</c>), which this mirrors.
/// </summary>
public sealed class FindDuplicateEmployeesQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _positionId;
    private readonly Guid _employeeId;

    public FindDuplicateEmployeesQueryHandlerTests()
    {
        var organization = Organization.Create("ORG", "GreenLand");
        var facility = Facility.Create(organization.Id, "MAIN", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Operations");
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "Operations", OrgUnitType.Department);
        var job = Job.Create("J1", "Staff", jobFamily.Id);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        _fixture.DbContext.AddRange(organization, facility, jobFamily, orgUnit, job, position);
        _positionId = position.Id;

        var employee = CreateEmployee("EMP0001", "Amina", "Haddad", new DateOnly(1990, 1, 1), "9901012345", "0791234567", "amina.haddad@example.com");
        _fixture.DbContext.Employees.Add(employee);
        _employeeId = employee.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private Employee CreateEmployee(
        string employeeNumber, string firstName, string lastName, DateOnly dateOfBirth,
        string? nationalId, string? phoneNumber, string? personalEmail) =>
        Employee.Create(
            employeeNumber, PersonName.Create(firstName, lastName), Gender.Female, dateOfBirth,
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, _positionId, 1m,
            nationalId: nationalId, phoneNumber: phoneNumber, personalEmail: personalEmail);

    [Fact]
    public async Task FindDuplicates_ByExistingEmployeeId_ScoresEmailAndPhoneMatch()
    {
        // NationalId is unique-constrained on Employee (a real duplicate there is already blocked at
        // the DB layer) -- this proves the fuzzier signals a unique index can't catch: same phone and
        // email under a different national id, a plausible re-entry-by-typo scenario.
        var duplicate = CreateEmployee("EMP0002", "Amina", "H.", new DateOnly(1985, 5, 5), "9901012399", "0791234567", "amina.haddad@example.com");
        var unrelated = CreateEmployee("EMP0003", "Sara", "Ali", new DateOnly(1992, 3, 3), "1234567890", "0799999999", "sara.ali@example.com");
        _fixture.DbContext.Employees.AddRange(duplicate, unrelated);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new FindDuplicateEmployeesQueryHandler(_fixture.DbContext);
        var result = await handler.Handle(new FindDuplicateEmployeesQuery(_employeeId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var top = Assert.Single(result.Value, e => e.EmployeeId == duplicate.Id);
        Assert.Contains("Email", top.MatchedOn);
        Assert.Contains("Phone", top.MatchedOn);
        Assert.DoesNotContain(result.Value, e => e.EmployeeId == unrelated.Id);
    }

    [Fact]
    public async Task FindDuplicates_PreHireProbe_MatchesNameAndDateOfBirth()
    {
        var handler = new FindDuplicateEmployeesQueryHandler(_fixture.DbContext);
        var result = await handler.Handle(
            new FindDuplicateEmployeesQuery(FirstName: "Amina", LastName: "Haddad", DateOfBirth: new DateOnly(1990, 1, 1)),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        var employee = Assert.Single(result.Value);
        Assert.Equal(_employeeId, employee.EmployeeId);
        Assert.Contains("Name+DateOfBirth", employee.MatchedOn);
    }

    [Fact]
    public async Task FindDuplicates_NoIdentifyingFieldsSupplied_ReturnsEmpty()
    {
        var handler = new FindDuplicateEmployeesQueryHandler(_fixture.DbContext);
        var result = await handler.Handle(new FindDuplicateEmployeesQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    public void Dispose() => _fixture.Dispose();
}
