using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PayrollBankPayments.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PayrollBankPayments.Commands.ReconcilePayrollBankBatch;

/// <summary>Reconciles based on the payment lines' own status: a batch reconciles fully only once every
/// line is <see cref="PayrollBankPaymentLineStatus.Paid"/> or <see cref="PayrollBankPaymentLineStatus.Rejected"/>
/// -- any line still <see cref="PayrollBankPaymentLineStatus.Pending"/> makes it partial.</summary>
public sealed class ReconcilePayrollBankBatchCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<ReconcilePayrollBankBatchCommand, Result>
{
    public async Task<Result> Handle(ReconcilePayrollBankBatchCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PayrollBankBatch>();
        var batch = await repository.GetByIdAsync(request.PayrollBankBatchId, cancellationToken);

        if (batch is null)
            return Result.Failure(Error.NotFound("PayrollBankBatch.NotFound", $"Bank batch '{request.PayrollBankBatchId}' was not found."));

        if (batch.Status != PayrollBankBatchStatus.Submitted)
            return Result.Failure(Error.Conflict("PayrollBankBatch.NotSubmitted", "Only a submitted batch can be reconciled."));

        var hasPending = await unitOfWork.Repository<PayrollBankPaymentLine>().ListAsync(
            new PayrollBankPaymentLinesByBatchSpec(batch.Id), cancellationToken);

        var isPartial = hasPending.Any(l => l.Status == PayrollBankPaymentLineStatus.Pending);

        batch.MarkReconciled(isPartial);
        repository.Update(batch);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
