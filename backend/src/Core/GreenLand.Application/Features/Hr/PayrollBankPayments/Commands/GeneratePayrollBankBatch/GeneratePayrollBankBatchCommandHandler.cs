using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.NumberingSequences;
using GreenLand.Application.Features.Hr.Payslips.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PayrollBankPayments.Commands.GeneratePayrollBankBatch;

public sealed class GeneratePayrollBankBatchCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GeneratePayrollBankBatchCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(GeneratePayrollBankBatchCommand request, CancellationToken cancellationToken)
    {
        var runRepository = unitOfWork.Repository<PayrollRun>();
        var run = await runRepository.GetByIdAsync(request.PayrollRunId, cancellationToken);

        if (run is null)
            return Result.Failure<Guid>(Error.NotFound("PayrollRun.NotFound", $"Payroll run '{request.PayrollRunId}' was not found."));

        if (run.Status != PayrollRunStatus.Locked)
            return Result.Failure<Guid>(Error.Conflict("PayrollRun.NotLocked", "Only a locked run can generate a bank payment batch."));

        // Spec §129 "Bank Accounts": a disbursing account must belong to a real facility -- a run with no
        // facility of its own (a genuinely company-wide run) has no facility to resolve one against.
        if (run.FacilityId is null)
        {
            return Result.Failure<Guid>(Error.Validation(
                "PayrollBankBatch.NoFacility", "This payroll run has no facility, so a facility bank account cannot be resolved."));
        }

        var bankAccount = await unitOfWork.Repository<FacilityBankAccount>().GetByIdAsync(request.FacilityBankAccountId, cancellationToken);

        if (bankAccount is null)
        {
            return Result.Failure<Guid>(Error.Validation(
                "PayrollBankBatch.InvalidFacilityBankAccount", "The specified facility bank account does not exist."));
        }

        if (bankAccount.FacilityId != run.FacilityId)
        {
            return Result.Failure<Guid>(Error.Validation(
                "PayrollBankBatch.FacilityBankAccountMismatch", "The specified facility bank account does not belong to this run's facility."));
        }

        if (!bankAccount.IsActive)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "PayrollBankBatch.NoActiveFacilityBankAccount", "The specified facility bank account is not active."));
        }

        string batchNumber;

        if (string.IsNullOrWhiteSpace(request.BatchNumber))
        {
            var generated = await NumberingSequenceResolver.GenerateNumberAsync(
                unitOfWork, NumberingSequenceType.PayrollBatchNumber, run.FacilityId, "PayrollBankBatch", "batch number", cancellationToken);

            if (generated.IsFailure)
                return Result.Failure<Guid>(generated.FirstError);

            batchNumber = generated.Value;
        }
        else
        {
            batchNumber = request.BatchNumber.Trim();
        }

        // Normalized here (not just inside PayrollBankBatch.Create) so the uniqueness check below compares
        // against exactly what will actually be persisted, for both an explicit and generated number.
        batchNumber = batchNumber.ToUpperInvariant();

        var numberTaken = await dbContext.PayrollBankBatches.AsNoTracking()
            .AnyAsync(b => b.BatchNumber == batchNumber, cancellationToken);

        if (numberTaken)
            return Result.Failure<Guid>(Error.Conflict("PayrollBankBatch.NumberTaken", $"Batch number '{batchNumber}' is already in use."));

        var now = dateTimeProvider.UtcNow;
        var batch = PayrollBankBatch.Create(run.Id, batchNumber, bankAccount.Id, bankAccount.BankName, now);
        await unitOfWork.Repository<PayrollBankBatch>().AddAsync(batch, cancellationToken);

        var payslips = await unitOfWork.Repository<Payslip>().ListAsync(new PayslipsByRunSpec(run.Id), cancellationToken);
        var lineRepository = unitOfWork.Repository<PayrollBankPaymentLine>();

        var payableEmployeeIds = payslips
            .Where(p => p.Status == PayslipStatus.Locked && p.NetPay > 0)
            .Select(p => p.EmployeeId)
            .ToHashSet();

        // One query for every employee on the batch instead of a GetById per payslip (a locked
        // run can hold hundreds), keyed by id for the bank-account lookup below.
        var bankAccountsByEmployeeId = await dbContext.Employees.AsNoTracking()
            .Where(e => payableEmployeeIds.Contains(e.Id))
            .ToDictionaryAsync(e => e.Id, e => e.BankAccountNumber, cancellationToken);

        foreach (var payslip in payslips)
        {
            if (payslip.Status != PayslipStatus.Locked || payslip.NetPay <= 0)
                continue;

            var bankAccountNumber = bankAccountsByEmployeeId.GetValueOrDefault(payslip.EmployeeId);
            var line = PayrollBankPaymentLine.Create(batch.Id, payslip.EmployeeId, payslip.NetPay, bankAccountNumber);
            await lineRepository.AddAsync(line, cancellationToken);
        }

        run.GenerateBankPayment();
        runRepository.Update(run);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(batch.Id);
    }
}
