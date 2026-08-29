using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.HrRequestTypes.Commands.UpdateHrRequestType;

public sealed class UpdateHrRequestTypeCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateHrRequestTypeCommand, Result>
{
    public async Task<Result> Handle(UpdateHrRequestTypeCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<HrRequestType>();
        var requestType = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (requestType is null)
            return Result.Failure(Error.NotFound("HrRequestType.NotFound", $"Request type '{request.Id}' was not found."));

        requestType.Update(request.Name, request.AllowedInitiator, request.RequiresAttachment, request.ArabicName, request.Description);

        repository.Update(requestType);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
