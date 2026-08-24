using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Onboarding.Commands.SetOnboardingTemplateActive;

public sealed class SetOnboardingTemplateActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetOnboardingTemplateActiveCommand, Result>
{
    public async Task<Result> Handle(SetOnboardingTemplateActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<OnboardingTemplate>();

        var template = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (template is null)
            return Result.Failure(Error.NotFound("OnboardingTemplate.NotFound", $"Onboarding template '{request.Id}' was not found."));

        if (request.IsActive)
            template.Activate();
        else
            template.Deactivate();

        repository.Update(template);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
