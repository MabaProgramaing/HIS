using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.OnCall.Commands.CreateOnCallActivation;

public sealed class CreateOnCallActivationCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateOnCallActivationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateOnCallActivationCommand request, CancellationToken cancellationToken)
    {
        var assignmentExists = await unitOfWork.Repository<OnCallAssignment>().GetByIdAsync(request.OnCallAssignmentId, cancellationToken) is not null;

        if (!assignmentExists)
            return Result.Failure<Guid>(Error.NotFound("OnCallAssignment.NotFound", $"On-call assignment '{request.OnCallAssignmentId}' was not found."));

        var activation = OnCallActivation.Create(request.OnCallAssignmentId, request.CallTime);

        await unitOfWork.Repository<OnCallActivation>().AddAsync(activation, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(activation.Id);
    }
}
