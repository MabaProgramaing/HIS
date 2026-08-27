using GreenLand.Application.Features.Hr.PayrollBankPayments.Commands.GeneratePayrollBankBatch;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.Features.Hr.PayrollBankPayments;

/// <summary>
/// Spec §129 "Bank Accounts" -- <see cref="GeneratePayrollBankBatchCommand.FacilityBankAccountId"/> must
/// resolve to an active <see cref="FacilityBankAccount"/> belonging to the run's own facility; every failure
/// mode is a clean <c>Result</c> failure, never an unhandled exception. Also covers spec §129 "Numbering
/// Sequences" for <see cref="GeneratePayrollBankBatchCommand.BatchNumber"/>, mirroring the same optional-number
/// resolution as Employee/Requisition.
/// </summary>
public sealed class GeneratePayrollBankBatchCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();
    private readonly Guid _facilityId;
    private readonly Guid _otherFacilityId;

    public GeneratePayrollBankBatchCommandHandlerTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var otherFacility = Facility.Create(organization.Id, "FAC2", "Second Hospital", FacilityType.Clinic);

        _fixture.DbContext.AddRange(organization, facility, otherFacility);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;
        _otherFacilityId = otherFacility.Id;
    }

    private GeneratePayrollBankBatchCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext, _clock);

    private Guid CreateLockedRun(Guid? facilityId)
    {
        var run = PayrollRun.Create($"PR-{Guid.NewGuid():N}", facilityId, PayrollRunType.Regular, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31), null);
        run.StartDataCollection();
        run.Calculate(hasExceptions: false, exceptionSummary: null);
        run.Validate();
        run.CompleteExceptionReview();
        run.SubmitForApproval();
        run.AdvanceApproval(_clock.UtcNow);
        run.AdvanceApproval(_clock.UtcNow);
        run.Lock(_clock.UtcNow);

        _fixture.DbContext.PayrollRuns.Add(run);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return run.Id;
    }

    private Guid CreateBankAccount(Guid facilityId, bool isActive = true)
    {
        var account = FacilityBankAccount.Create(facilityId, "National Bank", "ACC-001");
        if (!isActive)
            account.Deactivate();

        _fixture.DbContext.FacilityBankAccounts.Add(account);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return account.Id;
    }

    [Fact]
    public async Task Handle_ActiveMatchingBankAccount_SnapshotsBankName()
    {
        var runId = CreateLockedRun(_facilityId);
        var accountId = CreateBankAccount(_facilityId);

        var result = await CreateHandler().Handle(new GeneratePayrollBankBatchCommand(runId, "BATCH-001", accountId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var batch = await _fixture.UnitOfWork.Repository<PayrollBankBatch>().GetByIdAsync(result.Value, CancellationToken.None);
        Assert.Equal("National Bank", batch!.BankName);
        Assert.Equal(accountId, batch.FacilityBankAccountId);
    }

    [Fact]
    public async Task Handle_RunWithNoFacility_FailsCleanly()
    {
        var runId = CreateLockedRun(null);
        var accountId = CreateBankAccount(_facilityId);

        var result = await CreateHandler().Handle(new GeneratePayrollBankBatchCommand(runId, "BATCH-002", accountId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PayrollBankBatch.NoFacility", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_UnknownBankAccount_FailsCleanly()
    {
        var runId = CreateLockedRun(_facilityId);

        var result = await CreateHandler().Handle(new GeneratePayrollBankBatchCommand(runId, "BATCH-003", Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PayrollBankBatch.InvalidFacilityBankAccount", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_BankAccountBelongsToDifferentFacility_FailsCleanly()
    {
        var runId = CreateLockedRun(_facilityId);
        var accountId = CreateBankAccount(_otherFacilityId);

        var result = await CreateHandler().Handle(new GeneratePayrollBankBatchCommand(runId, "BATCH-004", accountId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PayrollBankBatch.FacilityBankAccountMismatch", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_InactiveBankAccount_FailsCleanly()
    {
        var runId = CreateLockedRun(_facilityId);
        var accountId = CreateBankAccount(_facilityId, isActive: false);

        var result = await CreateHandler().Handle(new GeneratePayrollBankBatchCommand(runId, "BATCH-005", accountId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PayrollBankBatch.NoActiveFacilityBankAccount", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NoBatchNumberWithFacilitySequence_Generates()
    {
        var runId = CreateLockedRun(_facilityId);
        var accountId = CreateBankAccount(_facilityId);
        _fixture.DbContext.NumberingSequences.Add(NumberingSequence.Create(_facilityId, NumberingSequenceType.PayrollBatchNumber, "BATCH-", 4));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GeneratePayrollBankBatchCommand(runId, null, accountId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var batch = await _fixture.UnitOfWork.Repository<PayrollBankBatch>().GetByIdAsync(result.Value, CancellationToken.None);
        Assert.Equal("BATCH-0001", batch!.BatchNumber);
    }

    public void Dispose() => _fixture.Dispose();
}
