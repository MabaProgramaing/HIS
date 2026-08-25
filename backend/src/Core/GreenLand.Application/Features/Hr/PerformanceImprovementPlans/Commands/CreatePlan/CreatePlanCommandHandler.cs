using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Commands.CreatePlan;

public sealed class CreatePlanCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreatePlanCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreatePlanCommand request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var managerExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.ManagerId, cancellationToken);

        if (!managerExists)
            return Result.Failure<Guid>(Error.Validation("PerformanceImprovementPlan.InvalidManager", "The specified manager does not exist."));

        if (request.HrRepresentativeId is not null)
        {
            var hrRepExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.HrRepresentativeId, cancellationToken);

            if (!hrRepExists)
                return Result.Failure<Guid>(Error.Validation("PerformanceImprovementPlan.InvalidHrRepresentative", "The specified HR representative does not exist."));
        }

        var plan = PerformanceImprovementPlan.Create(
            request.EmployeeId, request.ManagerId, request.Issue, request.ExpectedImprovement, request.SupportProvided,
            request.StartDate, request.EndDate, request.HrRepresentativeId);

        await unitOfWork.Repository<PerformanceImprovementPlan>().AddAsync(plan, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(plan.Id);
    }
}
