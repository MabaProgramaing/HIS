using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Benefits.Commands.SetBenefitPlanActive;

public sealed class SetBenefitPlanActiveCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<SetBenefitPlanActiveCommand, Result>
{
    public async Task<Result> Handle(SetBenefitPlanActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<BenefitPlan>();
        var plan = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (plan is null)
            return Result.Failure(Error.NotFound("BenefitPlan.NotFound", $"Benefit plan '{request.Id}' was not found."));

        if (request.IsActive)
            plan.Activate();
        else
            plan.Deactivate();

        repository.Update(plan);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
