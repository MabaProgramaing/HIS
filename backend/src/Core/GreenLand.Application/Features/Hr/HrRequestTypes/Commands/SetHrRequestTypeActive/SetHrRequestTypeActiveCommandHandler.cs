using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.HrRequestTypes.Commands.SetHrRequestTypeActive;

public sealed class SetHrRequestTypeActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetHrRequestTypeActiveCommand, Result>
{
    public async Task<Result> Handle(SetHrRequestTypeActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<HrRequestType>();
        var requestType = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (requestType is null)
            return Result.Failure(Error.NotFound("HrRequestType.NotFound", $"Request type '{request.Id}' was not found."));

        if (request.IsActive)
            requestType.Activate();
        else
            requestType.Deactivate();

        repository.Update(requestType);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
