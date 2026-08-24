using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.SuccessionPlanning.Commands.CreateSuccessionPlan;

public sealed class CreateSuccessionPlanCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateSuccessionPlanCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateSuccessionPlanCommand request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.Repository<Position>().GetByIdAsync(request.PositionId, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("Position.NotFound", $"Position '{request.PositionId}' was not found."));

        if (request.CurrentHolderEmployeeId is not null
            && await unitOfWork.Repository<Employee>().GetByIdAsync(request.CurrentHolderEmployeeId.Value, cancellationToken) is null)
        {
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.CurrentHolderEmployeeId}' was not found."));
        }

        var alreadyExists = await dbContext.SuccessionPlans.AsNoTracking()
            .AnyAsync(p => p.PositionId == request.PositionId, cancellationToken);

        if (alreadyExists)
            return Result.Failure<Guid>(Error.Conflict("SuccessionPlan.AlreadyExists", "A succession plan already exists for this position."));

        var plan = SuccessionPlan.Create(request.PositionId, request.CurrentHolderEmployeeId, request.RiskOfVacancy, request.Notes);

        await unitOfWork.Repository<SuccessionPlan>().AddAsync(plan, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(plan.Id);
    }
}
