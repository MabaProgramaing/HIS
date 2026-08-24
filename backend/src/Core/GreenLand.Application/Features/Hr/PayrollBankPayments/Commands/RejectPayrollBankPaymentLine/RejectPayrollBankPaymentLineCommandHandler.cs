using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PayrollBankPayments.Commands.RejectPayrollBankPaymentLine;

public sealed class RejectPayrollBankPaymentLineCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<RejectPayrollBankPaymentLineCommand, Result>
{
    public async Task<Result> Handle(RejectPayrollBankPaymentLineCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PayrollBankPaymentLine>();
        var line = await repository.GetByIdAsync(request.PayrollBankPaymentLineId, cancellationToken);

        if (line is null)
            return Result.Failure(Error.NotFound("PayrollBankPaymentLine.NotFound", $"Bank payment line '{request.PayrollBankPaymentLineId}' was not found."));

        if (line.Status != PayrollBankPaymentLineStatus.Pending)
            return Result.Failure(Error.Conflict("PayrollBankPaymentLine.NotPending", "Only a pending payment line can be rejected."));

        line.Reject(request.Reason);
        repository.Update(line);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
