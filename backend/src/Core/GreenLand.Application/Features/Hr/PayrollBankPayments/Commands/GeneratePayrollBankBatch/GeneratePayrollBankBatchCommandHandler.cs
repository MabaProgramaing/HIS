using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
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

        var numberTaken = await dbContext.PayrollBankBatches.AsNoTracking()
            .AnyAsync(b => b.BatchNumber == request.BatchNumber.Trim().ToUpper(), cancellationToken);

        if (numberTaken)
            return Result.Failure<Guid>(Error.Conflict("PayrollBankBatch.NumberTaken", $"Batch number '{request.BatchNumber}' is already in use."));

        var now = dateTimeProvider.UtcNow;
        var batch = PayrollBankBatch.Create(run.Id, request.BatchNumber, request.BankName, now);
        await unitOfWork.Repository<PayrollBankBatch>().AddAsync(batch, cancellationToken);

        var payslips = await unitOfWork.Repository<Payslip>().ListAsync(new PayslipsByRunSpec(run.Id), cancellationToken);
        var lineRepository = unitOfWork.Repository<PayrollBankPaymentLine>();
        var employeeRepository = unitOfWork.Repository<Employee>();

        foreach (var payslip in payslips)
        {
            if (payslip.Status != PayslipStatus.Locked || payslip.NetPay <= 0)
                continue;

            var employee = await employeeRepository.GetByIdAsync(payslip.EmployeeId, cancellationToken);
            var line = PayrollBankPaymentLine.Create(batch.Id, payslip.EmployeeId, payslip.NetPay, employee?.BankAccountNumber);
            await lineRepository.AddAsync(line, cancellationToken);
        }

        run.GenerateBankPayment();
        runRepository.Update(run);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(batch.Id);
    }
}
