using GreenLand.Application.Features.Hr.BulkImport;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.BulkImport;

/// <summary>P2 gap-analysis finding: "no bulk-import tooling for employees, opening leave balances, or
/// historical contracts." First test coverage for the three CSV-row-to-command mappers -- proves the
/// human-readable-identifier resolution (position code, employee number, leave type code) and the
/// column-level error reporting, since the mapped command's own business validation is already covered by
/// its own handler's tests (dispatching through the real command is the whole point of this design).</summary>
public sealed class BulkImportRowMapperTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private static Dictionary<string, string> Row(params (string Key, string Value)[] cells) =>
        new(cells.Select(c => new KeyValuePair<string, string>(c.Key, c.Value)), StringComparer.OrdinalIgnoreCase);

    private (Facility Facility, Position Position, Employee Employee) SeedFacilityPositionEmployee()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create("ICU-RN-1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        var managerPosition = Position.Create("ICU-MGR-1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        managerPosition.MarkFilled();
        var manager = Employee.Create(
            "MGR1", PersonName.Create("Manager", "One"), Gender.Male, new DateOnly(1980, 1, 1),
            new DateOnly(2015, 1, 1), EmployeeType.FullTime, managerPosition.Id, 1.0m);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, managerPosition, manager);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return (facility, position, manager);
    }

    [Fact]
    public async Task EmployeeMapper_ValidRow_ResolvesPositionAndManagerCodes()
    {
        var (_, position, manager) = SeedFacilityPositionEmployee();

        var row = Row(
            ("FirstName", "Jane"), ("LastName", "Doe"), ("Gender", "Female"), ("DateOfBirth", "1995-05-01"),
            ("HireDate", "2026-01-01"), ("EmployeeType", "FullTime"), ("PositionCode", "ICU-RN-1"), ("Fte", "1.0"),
            ("ManagerEmployeeNumber", "MGR1"));

        var result = await EmployeeBulkImportRowMapper.MapRowAsync(_fixture.DbContext, row, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.Equal(position.Id, result.Value.PositionId);
        Assert.Equal(manager.Id, result.Value.ManagerId);
        Assert.Equal("Jane", result.Value.FirstName);
    }

    [Fact]
    public async Task EmployeeMapper_UnknownPositionCode_FailsWithClearError()
    {
        SeedFacilityPositionEmployee();

        var row = Row(
            ("FirstName", "Jane"), ("LastName", "Doe"), ("Gender", "Female"), ("DateOfBirth", "1995-05-01"),
            ("HireDate", "2026-01-01"), ("EmployeeType", "FullTime"), ("PositionCode", "DOES-NOT-EXIST"), ("Fte", "1.0"));

        var result = await EmployeeBulkImportRowMapper.MapRowAsync(_fixture.DbContext, row, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BulkImport.UnknownPosition", result.FirstError.Code);
    }

    [Fact]
    public async Task EmployeeMapper_MissingRequiredColumn_FailsWithColumnName()
    {
        SeedFacilityPositionEmployee();

        var row = Row(("FirstName", "Jane")); // missing everything else, including PositionCode (resolved first)

        var result = await EmployeeBulkImportRowMapper.MapRowAsync(_fixture.DbContext, row, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BulkImport.InvalidRow", result.FirstError.Code);
        Assert.Contains("PositionCode", result.FirstError.Message);
    }

    [Fact]
    public async Task EmployeeMapper_InvalidEnumValue_FailsWithColumnName()
    {
        SeedFacilityPositionEmployee();

        var row = Row(
            ("FirstName", "Jane"), ("LastName", "Doe"), ("Gender", "NotAGender"), ("DateOfBirth", "1995-05-01"),
            ("HireDate", "2026-01-01"), ("EmployeeType", "FullTime"), ("PositionCode", "ICU-RN-1"), ("Fte", "1.0"));

        var result = await EmployeeBulkImportRowMapper.MapRowAsync(_fixture.DbContext, row, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Contains("Gender", result.FirstError.Message);
    }

    [Fact]
    public async Task LeaveBalanceMapper_ValidRow_ResolvesEmployeeAndLeaveTypeCodes()
    {
        var (_, _, manager) = SeedFacilityPositionEmployee();
        var leaveType = LeaveType.Create("ANNUAL", "Annual Leave", isPaid: true);
        _fixture.DbContext.Add(leaveType);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var row = Row(
            ("EmployeeNumber", "MGR1"), ("LeaveTypeCode", "ANNUAL"), ("PolicyYear", "2026"),
            ("OpeningBalance", "18"), ("EffectiveDate", "2026-01-01"));

        var result = await LeaveBalanceBulkImportRowMapper.MapRowAsync(_fixture.DbContext, row, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.Equal(manager.Id, result.Value.EmployeeId);
        Assert.Equal(leaveType.Id, result.Value.LeaveTypeId);
        Assert.Equal(18m, result.Value.OpeningBalance);
    }

    [Fact]
    public async Task LeaveBalanceMapper_UnknownEmployeeNumber_FailsWithClearError()
    {
        var row = Row(
            ("EmployeeNumber", "DOES-NOT-EXIST"), ("LeaveTypeCode", "ANNUAL"), ("PolicyYear", "2026"),
            ("OpeningBalance", "18"), ("EffectiveDate", "2026-01-01"));

        var result = await LeaveBalanceBulkImportRowMapper.MapRowAsync(_fixture.DbContext, row, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BulkImport.UnknownEmployee", result.FirstError.Code);
    }

    [Fact]
    public async Task ContractMapper_ValidRow_ResolvesEmployeeAndPositionCodes()
    {
        var (_, position, manager) = SeedFacilityPositionEmployee();

        var row = Row(
            ("ContractNumber", "CN-100"), ("EmployeeNumber", "MGR1"), ("PositionCode", "ICU-MGR-1"),
            ("ContractType", "Permanent"), ("StartDate", "2026-01-01"), ("BaseSalary", "5000"));

        var result = await ContractBulkImportRowMapper.MapRowAsync(_fixture.DbContext, row, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.Equal(manager.Id, result.Value.EmployeeId);
        Assert.Equal("CN-100", result.Value.ContractNumber);
        Assert.Equal(5000m, result.Value.BaseSalary);
    }

    [Fact]
    public async Task ContractMapper_UnknownPositionCode_FailsWithClearError()
    {
        SeedFacilityPositionEmployee();

        var row = Row(
            ("ContractNumber", "CN-100"), ("EmployeeNumber", "MGR1"), ("PositionCode", "DOES-NOT-EXIST"),
            ("ContractType", "Permanent"), ("StartDate", "2026-01-01"));

        var result = await ContractBulkImportRowMapper.MapRowAsync(_fixture.DbContext, row, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BulkImport.UnknownPosition", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
