using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Benefits.Commands.UpdateBenefitPlan;

public sealed class UpdateBenefitPlanCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<UpdateBenefitPlanCommand, Result>
{
    public async Task<Result> Handle(UpdateBenefitPlanCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<BenefitPlan>();
        var plan = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (plan is null)
            return Result.Failure(Error.NotFound("BenefitPlan.NotFound", $"Benefit plan '{request.Id}' was not found."));

        plan.Update(request.Name, request.EmployerCost, request.EmployeeCost, request.Description, request.AllowsDependents);

        repository.Update(plan);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
