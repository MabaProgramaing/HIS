using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Requisitions.Commands.ResumeRequisition;

public sealed class ResumeRequisitionCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<ResumeRequisitionCommand, Result>
{
    public async Task<Result> Handle(ResumeRequisitionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<RecruitmentRequisition>();

        var requisition = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (requisition is null)
            return Result.Failure(Error.NotFound("Requisition.NotFound", $"Requisition '{request.Id}' was not found."));

        if (requisition.Status != RequisitionStatus.OnHold)
            return Result.Failure(Error.Conflict("Requisition.NotOnHold", "Only a requisition on hold can be resumed."));

        requisition.Resume();

        repository.Update(requisition);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
