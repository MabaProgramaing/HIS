using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Goals.Commands.CreateGoal;

public sealed class CreateGoalCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateGoalCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateGoalCommand request, CancellationToken cancellationToken)
    {
        var employeeExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.EmployeeId, cancellationToken);

        if (!employeeExists)
            return Result.Failure<Guid>(Error.Validation("PerformanceGoal.InvalidEmployee", "The specified employee does not exist."));

        var cycleExists = await dbContext.PerformanceReviewCycles.AsNoTracking().AnyAsync(c => c.Id == request.CycleId, cancellationToken);

        if (!cycleExists)
            return Result.Failure<Guid>(Error.Validation("PerformanceGoal.InvalidCycle", "The specified performance review cycle does not exist."));

        var goal = PerformanceGoal.Create(
            request.EmployeeId, request.CycleId, request.Level, request.Description, request.Measurement,
            request.Target, request.Baseline, request.Weight, request.DueDate);

        await unitOfWork.Repository<PerformanceGoal>().AddAsync(goal, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(goal.Id);
    }
}
