using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Requisitions.Commands.PublishRequisition;

public sealed class PublishRequisitionCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<PublishRequisitionCommand, Result>
{
    public async Task<Result> Handle(PublishRequisitionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<RecruitmentRequisition>();

        var requisition = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (requisition is null)
            return Result.Failure(Error.NotFound("Requisition.NotFound", $"Requisition '{request.Id}' was not found."));

        if (requisition.Status != RequisitionStatus.Approved)
            return Result.Failure(Error.Conflict("Requisition.NotApproved", "Only an approved requisition can be published."));

        requisition.Publish(dateTimeProvider.UtcNow);

        repository.Update(requisition);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
