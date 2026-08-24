using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Requisitions.Commands.CancelRequisition;

public sealed class CancelRequisitionCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CancelRequisitionCommand, Result>
{
    public async Task<Result> Handle(CancelRequisitionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<RecruitmentRequisition>();

        var requisition = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (requisition is null)
            return Result.Failure(Error.NotFound("Requisition.NotFound", $"Requisition '{request.Id}' was not found."));

        if (requisition.Status is RequisitionStatus.Closed or RequisitionStatus.Cancelled)
            return Result.Failure(Error.Conflict("Requisition.AlreadyClosed", "This requisition is already closed."));

        requisition.Cancel();

        repository.Update(requisition);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
