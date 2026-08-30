using System.Text.RegularExpressions;
using GreenLand.Application.Features.Hr.PayrollAccounting.Commands.GeneratePayrollJournalEntry;
using GreenLand.Application.Features.Hr.PayrollAccounting.Commands.MarkPayrollJournalEntryExported;
using GreenLand.Application.Features.Hr.PayrollRuns;
using GreenLand.Application.Features.Hr.PayrollRuns.Commands.LockPayrollRun;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Hr.PayrollAccounting;

/// <summary>Spec §48 Detailed Payroll Reconciliation and Financial Controls gap-analysis finding:
/// <see cref="PayrollJournalEntry"/> previously had no batch number, checksum, or status at all -- once
/// generated there was no real reference an accountant could cite, and no way to detect its lines being
/// altered after the fact. First-ever coverage for this handler.</summary>
public sealed class GeneratePayrollJournalEntryCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _facilityId;
    private readonly Guid _employeeId;
    private readonly Guid _runId;

    public GeneratePayrollJournalEntryCommandHandlerTests()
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
        var contract = EmploymentContract.Create(
            "CTR1", employee.Id, position.Id, ContractType.Permanent, new DateOnly(2020, 1, 1), null, null, null, 3000m, null, null, null);
        contract.Activate();

        var numberingSequence = NumberingSequence.Create(facility.Id, NumberingSequenceType.PayrollJournalBatchNumber, "JRNL-", 4);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, employee, contract, numberingSequence);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;
        _employeeId = employee.Id;

        var run = PayrollRun.Create("PR-JRNL-0001", facility.Id, PayrollRunType.Regular, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31), null);
        run.StartDataCollection();
        _fixture.DbContext.PayrollRuns.Add(run);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        _runId = run.Id;

        var calcResult = PayrollCalculationRunner.CalculateForEmployeeAsync(_fixture.UnitOfWork, _fixture.DbContext, run, employee.Id, CancellationToken.None)
            .GetAwaiter().GetResult();
        _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None).GetAwaiter().GetResult();
        Assert.True(calcResult.Success, calcResult.ExceptionMessage);

        var trackedRun = _fixture.DbContext.PayrollRuns.Single(r => r.Id == run.Id);
        trackedRun.Calculate(false, null);
        trackedRun.Validate();
        trackedRun.CompleteExceptionReview();
        trackedRun.SubmitForApproval();
        trackedRun.AdvanceApproval(DateTimeOffset.UtcNow);
        trackedRun.AdvanceApproval(DateTimeOffset.UtcNow);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var lockResult = new LockPayrollRunCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberClock)
            .Handle(new LockPayrollRunCommand(run.Id), CancellationToken.None).GetAwaiter().GetResult();
        Assert.True(lockResult.IsSuccess, lockResult.IsFailure ? $"{lockResult.FirstError.Code}: {lockResult.FirstError.Message}" : null);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_LockedRunWithPayslips_GeneratesEntryWithRealBatchNumberAndChecksum()
    {
        var handler = new GeneratePayrollJournalEntryCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberClock);

        var result = await handler.Handle(new GeneratePayrollJournalEntryCommand(_runId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        var entry = _fixture.DbContext.PayrollJournalEntries.AsNoTracking().Single(e => e.Id == result.Value);
        Assert.StartsWith("JRNL-", entry.BatchNumber);
        Assert.Matches(new Regex("^[0-9a-f]{64}$"), entry.Checksum);
        Assert.Equal(PayrollJournalEntryStatus.Draft, entry.Status);
        Assert.Null(entry.ExportedAt);

        var lines = _fixture.DbContext.PayrollJournalLines.AsNoTracking().Where(l => l.PayrollJournalEntryId == entry.Id).ToList();
        Assert.NotEmpty(lines);
        Assert.Contains(lines, l => l.AccountCode == "NET-PAY-PAYABLE" && l.CreditAmount == 3000m);
    }

    [Fact]
    public async Task Handle_CalledTwiceForTheSameRun_FailsOnTheSecondCall()
    {
        var handler = new GeneratePayrollJournalEntryCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberClock);
        Assert.True((await handler.Handle(new GeneratePayrollJournalEntryCommand(_runId), CancellationToken.None)).IsSuccess);

        var secondResult = await handler.Handle(new GeneratePayrollJournalEntryCommand(_runId), CancellationToken.None);

        Assert.True(secondResult.IsFailure);
        Assert.Equal("PayrollJournalEntry.AlreadyExists", secondResult.FirstError.Code);
    }

    [Fact]
    public async Task MarkExported_DraftEntry_SetsStatusAndTimestamp()
    {
        var generateHandler = new GeneratePayrollJournalEntryCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberClock);
        var generated = await generateHandler.Handle(new GeneratePayrollJournalEntryCommand(_runId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var markExportedHandler = new MarkPayrollJournalEntryExportedCommandHandler(_fixture.UnitOfWork, _fixture.DocumentNumberClock);
        var result = await markExportedHandler.Handle(new MarkPayrollJournalEntryExportedCommand(generated.Value), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        var entry = _fixture.DbContext.PayrollJournalEntries.AsNoTracking().Single(e => e.Id == generated.Value);
        Assert.Equal(PayrollJournalEntryStatus.Exported, entry.Status);
        Assert.NotNull(entry.ExportedAt);
    }

    [Fact]
    public async Task MarkExported_AlreadyExportedEntry_Fails()
    {
        var generateHandler = new GeneratePayrollJournalEntryCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberClock);
        var generated = await generateHandler.Handle(new GeneratePayrollJournalEntryCommand(_runId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var markExportedHandler = new MarkPayrollJournalEntryExportedCommandHandler(_fixture.UnitOfWork, _fixture.DocumentNumberClock);
        await markExportedHandler.Handle(new MarkPayrollJournalEntryExportedCommand(generated.Value), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var secondResult = await markExportedHandler.Handle(new MarkPayrollJournalEntryExportedCommand(generated.Value), CancellationToken.None);

        Assert.True(secondResult.IsFailure);
        Assert.Equal("PayrollJournalEntry.NotDraft", secondResult.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
