using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Hr.Employees.Commands.HireEmployee;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.Employees;

/// <summary>
/// Spec §129 "Numbering Sequences" -- <see cref="HireEmployeeCommand.EmployeeNumber"/> is optional: when
/// omitted, an active facility-specific <see cref="NumberingSequence"/> wins over an active company-wide one,
/// which in turn is only used when no facility-specific sequence exists; when neither exists, the hire fails
/// cleanly rather than inventing a number. Supplying an explicit number is always used as-is, unchanged, even
/// when a sequence is configured -- proving 100% backward compatibility with every existing caller.
/// </summary>
public sealed class HireEmployeeCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _facilityId;
    private readonly Guid _jobId;
    private readonly Guid _orgUnitId;
    private readonly Guid _positionId;

    public HireEmployeeCommandHandlerTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, orgUnit, job, position);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;
        _jobId = job.Id;
        _orgUnitId = orgUnit.Id;
        _positionId = position.Id;
    }

    private HireEmployeeCommandHandler CreateHandler(IDateTimeProvider? dateTimeProvider = null) =>
        new(_fixture.UnitOfWork, _fixture.DbContext, dateTimeProvider ?? new FakeDateTimeProvider());

    private static HireEmployeeCommand BuildCommand(string? employeeNumber, Guid positionId, DateOnly? hireDate = null) => new(
        employeeNumber, "Sara", "Youssef", null, Gender.Female, new DateOnly(1990, 1, 1), hireDate ?? new DateOnly(2026, 1, 1),
        EmployeeType.FullTime, positionId, 1.0m, null, null, null, null, null, null, null, null, null, null, null, null, null, null);

    [Fact]
    public async Task Handle_NoEmployeeNumberAndNoSequenceConfigured_FailsCleanly()
    {
        var result = await CreateHandler().Handle(BuildCommand(null, _positionId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Employee.NoNumberingSequence", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NoEmployeeNumberWithCompanyWideSequence_GeneratesAndIncrements()
    {
        var sequence = NumberingSequence.Create(null, NumberingSequenceType.EmployeeNumber, "EMP-", 4);
        _fixture.DbContext.NumberingSequences.Add(sequence);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var first = await CreateHandler().Handle(BuildCommand(null, _positionId), CancellationToken.None);
        Assert.True(first.IsSuccess, first.IsFailure ? first.FirstError.Message : null);

        var firstEmployee = await _fixture.UnitOfWork.Repository<Employee>().GetByIdAsync(first.Value, CancellationToken.None);
        Assert.Equal("EMP-0001", firstEmployee!.EmployeeNumber);

        // Second hire needs a fresh vacant position -- the first hire filled the shared one.
        var position2 = Position.Create("POS2", _jobId, _facilityId, _orgUnitId, PositionEmploymentType.FullTime);
        _fixture.DbContext.Positions.Add(position2);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await CreateHandler().Handle(BuildCommand(null, position2.Id), CancellationToken.None);
        Assert.True(second.IsSuccess, second.IsFailure ? second.FirstError.Message : null);

        var secondEmployee = await _fixture.UnitOfWork.Repository<Employee>().GetByIdAsync(second.Value, CancellationToken.None);
        Assert.Equal("EMP-0002", secondEmployee!.EmployeeNumber);
    }

    [Fact]
    public async Task Handle_NoEmployeeNumberWithBothSequences_PrefersFacilitySpecific()
    {
        _fixture.DbContext.NumberingSequences.Add(NumberingSequence.Create(null, NumberingSequenceType.EmployeeNumber, "GLOBAL-", 3));
        _fixture.DbContext.NumberingSequences.Add(NumberingSequence.Create(_facilityId, NumberingSequenceType.EmployeeNumber, "FAC1-", 3));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(BuildCommand(null, _positionId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var employee = await _fixture.UnitOfWork.Repository<Employee>().GetByIdAsync(result.Value, CancellationToken.None);
        Assert.Equal("FAC1-001", employee!.EmployeeNumber);
    }

    [Fact]
    public async Task Handle_ExplicitEmployeeNumberSupplied_UsedAsIsAndSequenceUntouched()
    {
        var sequence = NumberingSequence.Create(null, NumberingSequenceType.EmployeeNumber, "EMP-", 4);
        _fixture.DbContext.NumberingSequences.Add(sequence);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(BuildCommand("MANUAL-001", _positionId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var employee = await _fixture.UnitOfWork.Repository<Employee>().GetByIdAsync(result.Value, CancellationToken.None);
        Assert.Equal("MANUAL-001", employee!.EmployeeNumber);

        var reloadedSequence = await _fixture.UnitOfWork.Repository<NumberingSequence>().GetByIdAsync(sequence.Id, CancellationToken.None);
        Assert.Equal(1, reloadedSequence!.NextValue);
    }

    [Fact]
    public async Task Handle_FutureDatedHire_StartsPreHireAndInactive()
    {
        var clock = new MutableDateTimeProvider(new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero));

        var result = await CreateHandler(clock).Handle(BuildCommand("PREHIRE-001", _positionId, new DateOnly(2026, 3, 15)), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var employee = await _fixture.UnitOfWork.Repository<Employee>().GetByIdAsync(result.Value, CancellationToken.None);
        Assert.Equal(EmploymentStatus.PreHire, employee!.EmploymentStatus);
        Assert.False(employee.IsActive);
    }

    [Fact]
    public async Task Handle_SameDayHire_StartsActiveAsBefore()
    {
        var clock = new MutableDateTimeProvider(new DateTimeOffset(2026, 3, 15, 0, 0, 0, TimeSpan.Zero));

        var result = await CreateHandler(clock).Handle(BuildCommand("SAMEDAY-001", _positionId, new DateOnly(2026, 3, 15)), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var employee = await _fixture.UnitOfWork.Repository<Employee>().GetByIdAsync(result.Value, CancellationToken.None);
        Assert.Equal(EmploymentStatus.Active, employee!.EmploymentStatus);
        Assert.True(employee.IsActive);
    }

    public void Dispose() => _fixture.Dispose();
}
