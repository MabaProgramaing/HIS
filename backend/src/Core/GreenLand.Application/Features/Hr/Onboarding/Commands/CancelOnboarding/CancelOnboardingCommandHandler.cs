using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Onboarding.Commands.CancelOnboarding;

public sealed class CancelOnboardingCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CancelOnboardingCommand, Result>
{
    public async Task<Result> Handle(CancelOnboardingCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<OnboardingInstance>();

        var instance = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (instance is null)
            return Result.Failure(Error.NotFound("OnboardingInstance.NotFound", $"Onboarding instance '{request.Id}' was not found."));

        if (instance.Status != OnboardingInstanceStatus.InProgress)
            return Result.Failure(Error.Conflict("OnboardingInstance.InvalidState", "Only an in-progress onboarding can be cancelled."));

        instance.Cancel();

        repository.Update(instance);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
