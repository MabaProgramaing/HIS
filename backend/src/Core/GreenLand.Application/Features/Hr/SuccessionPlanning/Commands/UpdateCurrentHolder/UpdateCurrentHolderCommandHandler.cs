using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.SuccessionPlanning.Commands.UpdateCurrentHolder;

public sealed class UpdateCurrentHolderCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<UpdateCurrentHolderCommand, Result>
{
    public async Task<Result> Handle(UpdateCurrentHolderCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<SuccessionPlan>();
        var plan = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (plan is null)
            return Result.Failure(Error.NotFound("SuccessionPlan.NotFound", $"Succession plan '{request.Id}' was not found."));

        if (request.CurrentHolderEmployeeId is not null
            && await unitOfWork.Repository<Employee>().GetByIdAsync(request.CurrentHolderEmployeeId.Value, cancellationToken) is null)
        {
            return Result.Failure(Error.NotFound("Employee.NotFound", $"Employee '{request.CurrentHolderEmployeeId}' was not found."));
        }

        plan.UpdateCurrentHolder(request.CurrentHolderEmployeeId);

        repository.Update(plan);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
