using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.ResignationRequests.Commands.AcknowledgeResignationRequest;

public sealed class AcknowledgeResignationRequestCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<AcknowledgeResignationRequestCommand, Result>
{
    public async Task<Result> Handle(AcknowledgeResignationRequestCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ResignationRequest>();
        var resignationRequest = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (resignationRequest is null)
            return Result.Failure(Error.NotFound("ResignationRequest.NotFound", $"Resignation request '{request.Id}' was not found."));

        if (resignationRequest.Status != ResignationRequestStatus.Submitted)
            return Result.Failure(Error.Conflict("ResignationRequest.NotSubmitted", "Only a submitted resignation request can be acknowledged."));

        resignationRequest.Acknowledge(request.Comments);
        repository.Update(resignationRequest);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
