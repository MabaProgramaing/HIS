using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Cycles.Commands.CreateCycle;

public sealed class CreateCycleCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<CreateCycleCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateCycleCommand request, CancellationToken cancellationToken)
    {
        var cycle = PerformanceReviewCycle.Create(
            request.Name, request.StartDate, request.EndDate,
            request.GoalsWeight, request.CompetenciesWeight, request.BehaviorWeight, request.AttendanceWeight);

        await unitOfWork.Repository<PerformanceReviewCycle>().AddAsync(cycle, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(cycle.Id);
    }
}
