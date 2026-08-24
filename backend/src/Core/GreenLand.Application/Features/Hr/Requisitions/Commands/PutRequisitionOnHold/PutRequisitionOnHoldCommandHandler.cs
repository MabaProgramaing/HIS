using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Requisitions.Commands.PutRequisitionOnHold;

public sealed class PutRequisitionOnHoldCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<PutRequisitionOnHoldCommand, Result>
{
    public async Task<Result> Handle(PutRequisitionOnHoldCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<RecruitmentRequisition>();

        var requisition = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (requisition is null)
            return Result.Failure(Error.NotFound("Requisition.NotFound", $"Requisition '{request.Id}' was not found."));

        if (requisition.Status != RequisitionStatus.Published)
            return Result.Failure(Error.Conflict("Requisition.NotPublished", "Only a published requisition can be put on hold."));

        requisition.PutOnHold();

        repository.Update(requisition);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
