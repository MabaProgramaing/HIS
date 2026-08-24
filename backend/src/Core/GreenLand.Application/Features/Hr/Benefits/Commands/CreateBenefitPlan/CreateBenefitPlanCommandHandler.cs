using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Benefits.Commands.CreateBenefitPlan;

public sealed class CreateBenefitPlanCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateBenefitPlanCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateBenefitPlanCommand request, CancellationToken cancellationToken)
    {
        var codeTaken = await dbContext.BenefitPlans.AsNoTracking()
            .AnyAsync(p => p.Code == request.Code.Trim().ToUpper(), cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("BenefitPlan.CodeTaken", $"Benefit plan code '{request.Code}' is already in use."));

        var plan = BenefitPlan.Create(request.Code, request.Name, request.PlanType, request.EmployerCost, request.EmployeeCost, request.Description, request.AllowsDependents);

        await unitOfWork.Repository<BenefitPlan>().AddAsync(plan, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(plan.Id);
    }
}
