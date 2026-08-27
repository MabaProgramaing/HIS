using GreenLand.Application.Common.Services;
using GreenLand.Application.Features.Hr.Employees.Queries.GetEmployeeById;
using GreenLand.Application.Features.Hr.Employees.Queries.ListEmployees;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.Employees;

/// <summary>
/// Spec §176/§124: National ID, Passport Number, Bank Account Number, and IBAN must be masked for a caller
/// without the new <c>hr:employees:pii:read</c> permission, unmasked for a caller who holds it -- exercised
/// against a real (SQLite in-memory) ApplicationDbContext through the actual query handlers, the same
/// pattern <c>CompensationWorkflowRetrofitTests</c> established for handler-level tests in this suite.
/// </summary>
public sealed class EmployeePiiMaskingTests : IDisposable
{
    private const string NationalId = "29912345671234";
    private const string PassportNumber = "P987654321";
    private const string BankAccountNumber = "0011002200330044";
    private const string Iban = "AE070331234567890123456";

    private readonly SqliteInMemoryFixture _fixture;
    private readonly Guid _employeeId;

    public EmployeePiiMaskingTests()
    {
        _fixture = new SqliteInMemoryFixture();

        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);

        var employee = Employee.Create(
            "EMP1", PersonName.Create("Sara", "Youssef"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m,
            nationalId: NationalId, passportNumber: PassportNumber);
        employee.UpdateBankingInfo("First National Bank", BankAccountNumber, Iban);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, orgUnit, job, position, employee);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _employeeId = employee.Id;
    }

    [Fact]
    public async Task GetEmployeeById_WithoutPiiPermission_MasksAllFourFields()
    {
        var currentUser = new FakeCurrentUserService { GrantedPermissions = ["hr:employees:read"] };
        var handler = new GetEmployeeByIdQueryHandler(_fixture.DbContext, currentUser);

        var result = await handler.Handle(new GetEmployeeByIdQuery(_employeeId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(SensitiveDataMasker.MaskExceptLast(NationalId), result.Value.NationalId);
        Assert.Equal(SensitiveDataMasker.MaskExceptLast(PassportNumber), result.Value.PassportNumber);
        Assert.Equal(SensitiveDataMasker.MaskExceptLast(BankAccountNumber), result.Value.BankAccountNumber);
        Assert.Equal(SensitiveDataMasker.MaskExceptLast(Iban), result.Value.Iban);
        Assert.NotEqual(NationalId, result.Value.NationalId);
        Assert.EndsWith("1234", result.Value.NationalId);
        Assert.Equal("First National Bank", result.Value.BankName); // bank name identifies the bank, not the account holder -- never masked
    }

    [Fact]
    public async Task GetEmployeeById_WithPiiPermission_ReturnsUnmaskedValues()
    {
        var currentUser = new FakeCurrentUserService { GrantedPermissions = ["hr:employees:read", "hr:employees:pii:read"] };
        var handler = new GetEmployeeByIdQueryHandler(_fixture.DbContext, currentUser);

        var result = await handler.Handle(new GetEmployeeByIdQuery(_employeeId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(NationalId, result.Value.NationalId);
        Assert.Equal(PassportNumber, result.Value.PassportNumber);
        Assert.Equal(BankAccountNumber, result.Value.BankAccountNumber);
        Assert.Equal(Iban, result.Value.Iban);
    }

    [Fact]
    public async Task ListEmployees_WithoutPiiPermission_MasksEveryRow()
    {
        var currentUser = new FakeCurrentUserService { GrantedPermissions = ["hr:employees:read"] };
        var handler = new ListEmployeesQueryHandler(_fixture.DbContext, currentUser);

        var result = await handler.Handle(new ListEmployeesQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var row = Assert.Single(result.Value.Items);
        Assert.Equal(SensitiveDataMasker.MaskExceptLast(NationalId), row.NationalId);
        Assert.Equal(SensitiveDataMasker.MaskExceptLast(BankAccountNumber), row.BankAccountNumber);
    }

    [Fact]
    public async Task ListEmployees_WithPiiPermission_ReturnsUnmaskedValues()
    {
        var currentUser = new FakeCurrentUserService { GrantedPermissions = ["hr:employees:read", "hr:employees:pii:read"] };
        var handler = new ListEmployeesQueryHandler(_fixture.DbContext, currentUser);

        var result = await handler.Handle(new ListEmployeesQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var row = Assert.Single(result.Value.Items);
        Assert.Equal(NationalId, row.NationalId);
        Assert.Equal(BankAccountNumber, row.BankAccountNumber);
    }

    public void Dispose() => _fixture.Dispose();
}
