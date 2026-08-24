using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Requisitions.Commands.SubmitRequisitionForApproval;

public sealed class SubmitRequisitionForApprovalCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SubmitRequisitionForApprovalCommand, Result>
{
    public async Task<Result> Handle(SubmitRequisitionForApprovalCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<RecruitmentRequisition>();

        var requisition = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (requisition is null)
            return Result.Failure(Error.NotFound("Requisition.NotFound", $"Requisition '{request.Id}' was not found."));

        if (requisition.Status != RequisitionStatus.Draft)
            return Result.Failure(Error.Conflict("Requisition.NotDraft", "Only a draft requisition can be submitted for approval."));

        requisition.SubmitForApproval();

        repository.Update(requisition);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
