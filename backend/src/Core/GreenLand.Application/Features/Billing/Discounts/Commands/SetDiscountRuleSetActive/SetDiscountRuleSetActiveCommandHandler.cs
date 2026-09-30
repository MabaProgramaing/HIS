using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.Discounts.Commands.SetDiscountRuleSetActive;

public sealed class SetDiscountRuleSetActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetDiscountRuleSetActiveCommand, Result>
{
    public async Task<Result> Handle(SetDiscountRuleSetActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<DiscountRuleSet>();
        var ruleSet = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (ruleSet is null)
            return Result.Failure(Error.NotFound("DiscountRuleSet.NotFound", $"Discount rule set '{request.Id}' was not found."));

        if (request.IsActive)
            ruleSet.Reactivate();
        else
            ruleSet.Deactivate();

        repository.Update(ruleSet);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
