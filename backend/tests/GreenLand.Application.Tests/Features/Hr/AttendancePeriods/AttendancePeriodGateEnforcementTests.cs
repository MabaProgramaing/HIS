using GreenLand.Application.Features.Hr.Attendance.Commands.RecalculateAttendance;
using GreenLand.Application.Features.Hr.RawAttendance.Commands.IngestDevicePunches;
using GreenLand.Application.Features.Hr.RawAttendance.Commands.RecordManualPunch;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.AttendancePeriods;

/// <summary>
/// P1 gap-analysis finding (spec §13.5): "Closed periods cannot be silently changed." Confirmed via grep
/// this enforcement had zero test coverage before this file, since AttendancePeriodGate (and the closed
/// period concept itself) is entirely new. Deliberately does NOT test
/// ApproveAttendanceAdjustmentCommandHandler here -- that handler is the spec's own sanctioned "controlled
/// adjustment record" path and must keep recalculating through a closed period unaffected.
/// </summary>
public sealed class AttendancePeriodGateEnforcementTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _facilityId;
    private readonly Guid _employeeId;

    private static readonly DateOnly ClosedDate = new(2026, 3, 10);
    private static readonly DateOnly OpenDate = new(2026, 4, 10);

    public AttendancePeriodGateEnforcementTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create("POS-GATE1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();

        var employee = Employee.Create(
            "GATE-EMP", PersonName.Create("Test", "Gate"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        var closedPeriod = AttendancePeriod.Create(facility.Id, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        closedPeriod.SubmitForReview(DateTimeOffset.UtcNow);
        closedPeriod.Close(DateTimeOffset.UtcNow);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, employee, closedPeriod);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;
        _employeeId = employee.Id;
    }

    [Fact]
    public async Task RecordManualPunch_ForClosedPeriodDate_RecordsPunchButSkipsRecalculation()
    {
        var handler = new RecordManualPunchCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, new FakeDateTimeProvider());
        var punchTimestamp = ClosedDate.ToDateTime(new TimeOnly(8, 0)).ToUniversalTime();

        var command = new RecordManualPunchCommand(_employeeId, punchTimestamp, PunchType.CheckIn, AttendanceSource.Manual, null);
        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        Assert.True(_fixture.DbContext.RawAttendanceTransactions.Any(t => t.Id == result.Value));
        Assert.False(_fixture.DbContext.AttendanceRecords.Any(r => r.EmployeeId == _employeeId && r.AttendanceDate == ClosedDate));
    }

    [Fact]
    public async Task RecordManualPunch_ForOpenPeriodDate_RecalculatesNormally()
    {
        var handler = new RecordManualPunchCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, new FakeDateTimeProvider());
        var punchTimestamp = OpenDate.ToDateTime(new TimeOnly(8, 0)).ToUniversalTime();

        var command = new RecordManualPunchCommand(_employeeId, punchTimestamp, PunchType.CheckIn, AttendanceSource.Manual, null);
        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.True(_fixture.DbContext.AttendanceRecords.Any(r => r.EmployeeId == _employeeId && r.AttendanceDate == OpenDate));
    }

    [Fact]
    public async Task IngestDevicePunches_ForClosedPeriodDate_RecordsPunchButSkipsRecalculation()
    {
        var device = BiometricDevice.Create(_facilityId, null, "DEV-1", "Main Entrance", BiometricDeviceType.Fingerprint, "Acme", null, null);
        _fixture.DbContext.BiometricDevices.Add(device);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new IngestDevicePunchesCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, new FakeDateTimeProvider());
        var punchTimestamp = ClosedDate.ToDateTime(new TimeOnly(8, 0)).ToUniversalTime();

        var command = new IngestDevicePunchesCommand(device.Id, null, [new IngestPunchItem(_employeeId, punchTimestamp, PunchType.CheckIn, null, null)]);
        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.True(_fixture.DbContext.RawAttendanceTransactions.Any(t => t.EmployeeId == _employeeId && t.PunchTimestamp == punchTimestamp));
        Assert.False(_fixture.DbContext.AttendanceRecords.Any(r => r.EmployeeId == _employeeId && r.AttendanceDate == ClosedDate));
    }

    [Fact]
    public async Task RecalculateAttendance_ForClosedPeriodDate_FailsLoudly()
    {
        var handler = new RecalculateAttendanceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, new FakeDateTimeProvider());

        var result = await handler.Handle(new RecalculateAttendanceCommand(_employeeId, ClosedDate, ClosedDate), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Attendance.PeriodClosed", result.FirstError.Code);
    }

    [Fact]
    public async Task RecalculateAttendance_ForOpenPeriodDate_Succeeds()
    {
        var handler = new RecalculateAttendanceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, new FakeDateTimeProvider());

        var result = await handler.Handle(new RecalculateAttendanceCommand(_employeeId, OpenDate, OpenDate), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
    }

    public void Dispose() => _fixture.Dispose();
}
