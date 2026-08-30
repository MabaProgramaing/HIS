using GreenLand.Application.Features.Hr.LeaveBalances;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.LeaveBalances;

/// <summary>P2 gap-analysis finding: there was no way, even one record at a time, to give a migrated-in
/// employee a nonzero starting leave balance -- <see cref="LeaveBalance.Apply"/> structurally refuses an
/// <see cref="LeaveLedgerEntryType.OpeningBalance"/> movement, so <see cref="LeaveLedgerPoster.PostOpeningBalanceAsync"/>
/// is the first code path that can ever create one. First test coverage for it.</summary>
public sealed class LeaveLedgerPosterOpeningBalanceTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _employeeId;
    private readonly Guid _leaveTypeId;

    public LeaveLedgerPosterOpeningBalanceTests()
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
        var leaveType = LeaveType.Create("ANNUAL", "Annual Leave", isPaid: true);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, employee, leaveType);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _employeeId = employee.Id;
        _leaveTypeId = leaveType.Id;
    }

    [Fact]
    public async Task PostOpeningBalanceAsync_NoExistingBalance_CreatesBalanceAndLedgerEntry()
    {
        var result = await LeaveLedgerPoster.PostOpeningBalanceAsync(
            _fixture.UnitOfWork, _employeeId, _leaveTypeId, 2026, 15m, new DateOnly(2026, 1, 1), "Migrated from old system", CancellationToken.None);

        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(15m, result.Value.OpeningBalance);
        Assert.Equal(15m, result.Value.RemainingBalance);

        var ledgerEntry = Assert.Single(_fixture.DbContext.LeaveLedgerEntries);
        Assert.Equal(LeaveLedgerEntryType.OpeningBalance, ledgerEntry.EntryType);
        Assert.Equal(15m, ledgerEntry.Amount);
        Assert.Equal("Migrated from old system", ledgerEntry.Notes);
    }

    [Fact]
    public async Task PostOpeningBalanceAsync_BalanceAlreadyExists_Fails()
    {
        var existing = LeaveBalance.Create(_employeeId, _leaveTypeId, 2026, 0m);
        _fixture.DbContext.Add(existing);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await LeaveLedgerPoster.PostOpeningBalanceAsync(
            _fixture.UnitOfWork, _employeeId, _leaveTypeId, 2026, 15m, new DateOnly(2026, 1, 1), null, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("LeaveBalance.OpeningBalanceAlreadySet", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
