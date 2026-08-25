using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.SuccessionPlanning.Commands.ActivateSuccessionPlan;

public sealed class ActivateSuccessionPlanCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<ActivateSuccessionPlanCommand, Result>
{
    public async Task<Result> Handle(ActivateSuccessionPlanCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<SuccessionPlan>();
        var plan = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (plan is null)
            return Result.Failure(Error.NotFound("SuccessionPlan.NotFound", $"Succession plan '{request.Id}' was not found."));

        plan.Activate();

        repository.Update(plan);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
