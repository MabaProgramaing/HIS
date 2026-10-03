using GreenLand.Application.Features.Hr.LeaveBalances.Queries.ListLeaveBalances;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.LeaveBalances;

/// <summary>
/// The Arabic name on a balance row. Everything else about a leave type travels with its catalog
/// entry, which a screen listing types already fetches -- but the phone's home screen shows one
/// balance and no catalog, so a row that carries only the English name is a row it can only render
/// in English.
/// </summary>
public sealed class ListLeaveBalancesQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private Employee SeedEmployee()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();
        var employee = Employee.Create(
            "EMP1", PersonName.Create("Test", "Employee"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, employee);
        _fixture.DbContext.SaveChanges();

        return employee;
    }

    private void SeedBalance(Employee employee, LeaveType leaveType)
    {
        _fixture.DbContext.Add(leaveType);
        _fixture.DbContext.Add(LeaveBalance.Create(employee.Id, leaveType.Id, 2026, 21m));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_LeaveTypeWithArabicName_CarriesItOnTheRow()
    {
        var employee = SeedEmployee();
        SeedBalance(employee, LeaveType.Create("ANNUAL", "Annual Leave", isPaid: true, arabicName: "إجازة سنوية"));

        var result = await new ListLeaveBalancesQueryHandler(_fixture.DbContext)
            .Handle(new ListLeaveBalancesQuery(employee.Id, null, null), CancellationToken.None);

        var balance = Assert.Single(result.Value);
        Assert.Equal("Annual Leave", balance.LeaveTypeName);
        Assert.Equal("إجازة سنوية", balance.LeaveTypeArabicName);
    }

    [Fact]
    public async Task Handle_LeaveTypeWithoutArabicName_LeavesItNullRatherThanEchoingTheEnglish()
    {
        // A reader can tell "nobody has named this in Arabic" from null and fall back deliberately;
        // an echoed English name looks like a translation that happens to be in Latin letters.
        var employee = SeedEmployee();
        SeedBalance(employee, LeaveType.Create("UNPAID", "Unpaid Leave", isPaid: false));

        var result = await new ListLeaveBalancesQueryHandler(_fixture.DbContext)
            .Handle(new ListLeaveBalancesQuery(employee.Id, null, null), CancellationToken.None);

        var balance = Assert.Single(result.Value);
        Assert.Null(balance.LeaveTypeArabicName);
    }

    public void Dispose() => _fixture.Dispose();
}
