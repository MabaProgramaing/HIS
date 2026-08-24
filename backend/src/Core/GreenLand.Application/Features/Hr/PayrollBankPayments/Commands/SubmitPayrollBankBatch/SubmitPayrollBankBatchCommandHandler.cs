using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PayrollBankPayments.Commands.SubmitPayrollBankBatch;

public sealed class SubmitPayrollBankBatchCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SubmitPayrollBankBatchCommand, Result>
{
    public async Task<Result> Handle(SubmitPayrollBankBatchCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PayrollBankBatch>();
        var batch = await repository.GetByIdAsync(request.PayrollBankBatchId, cancellationToken);

        if (batch is null)
            return Result.Failure(Error.NotFound("PayrollBankBatch.NotFound", $"Bank batch '{request.PayrollBankBatchId}' was not found."));

        if (batch.Status != PayrollBankBatchStatus.Generated)
            return Result.Failure(Error.Conflict("PayrollBankBatch.NotGenerated", "Only a generated batch can be marked submitted."));

        batch.MarkSubmitted();
        repository.Update(batch);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
