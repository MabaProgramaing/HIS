using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.SetInsurancePlanActive;

public sealed class SetInsurancePlanActiveCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<SetInsurancePlanActiveCommand, Result>
{
    public async Task<Result> Handle(SetInsurancePlanActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<InsurancePlan>();
        var plan = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (plan is null)
            return Result.Failure(Error.NotFound("InsurancePlan.NotFound", $"Insurance plan '{request.Id}' was not found."));

        if (request.IsActive)
            plan.Activate();
        else
            plan.Deactivate();

        repository.Update(plan);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
