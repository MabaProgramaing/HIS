using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Payslips.Commands.VoidPayslip;

public sealed class VoidPayslipCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<VoidPayslipCommand, Result>
{
    public async Task<Result> Handle(VoidPayslipCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Payslip>();
        var payslip = await repository.GetByIdAsync(request.PayslipId, cancellationToken);

        if (payslip is null)
            return Result.Failure(Error.NotFound("Payslip.NotFound", $"Payslip '{request.PayslipId}' was not found."));

        if (payslip.Status is not (PayslipStatus.Calculated or PayslipStatus.Locked))
            return Result.Failure(Error.Conflict("Payslip.CannotVoid", "Only a calculated or locked payslip can be voided."));

        payslip.Void(request.Reason);
        repository.Update(payslip);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
