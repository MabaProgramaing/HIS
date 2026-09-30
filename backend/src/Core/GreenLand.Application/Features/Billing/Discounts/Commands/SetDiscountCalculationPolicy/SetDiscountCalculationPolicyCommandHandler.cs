using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Discounts.Commands.SetDiscountCalculationPolicy;

public sealed class SetDiscountCalculationPolicyCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<SetDiscountCalculationPolicyCommand, Result>
{
    public async Task<Result> Handle(SetDiscountCalculationPolicyCommand request, CancellationToken cancellationToken)
    {
        var policy = await dbContext.DiscountCalculationPolicies.FirstOrDefaultAsync(p => p.Direction == request.Direction, cancellationToken);

        try
        {
            if (policy is null)
            {
                policy = DiscountCalculationPolicy.Create(request.Direction, request.FirstStage, request.SecondStage, request.ThirdStage, request.TaxBase);
                await unitOfWork.Repository<DiscountCalculationPolicy>().AddAsync(policy, cancellationToken);
            }
            else
            {
                policy.Configure(request.FirstStage, request.SecondStage, request.ThirdStage, request.TaxBase);
                unitOfWork.Repository<DiscountCalculationPolicy>().Update(policy);
            }
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("DiscountCalculationPolicy.Invalid", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
