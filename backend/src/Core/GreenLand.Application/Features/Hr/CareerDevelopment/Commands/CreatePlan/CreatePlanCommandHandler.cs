using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.CareerDevelopment.Commands.CreatePlan;

public sealed class CreatePlanCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<CreatePlanCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreatePlanCommand request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        if (request.TargetPositionId is not null
            && await unitOfWork.Repository<Position>().GetByIdAsync(request.TargetPositionId.Value, cancellationToken) is null)
        {
            return Result.Failure<Guid>(Error.NotFound("Position.NotFound", $"Position '{request.TargetPositionId}' was not found."));
        }

        var plan = CareerDevelopmentPlan.Create(request.EmployeeId, request.CareerGoal, request.TargetPositionId, request.Notes);

        await unitOfWork.Repository<CareerDevelopmentPlan>().AddAsync(plan, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(plan.Id);
    }
}
