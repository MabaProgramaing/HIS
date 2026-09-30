using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Discounts.Commands.AddDiscountRule;

public sealed class AddDiscountRuleCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<AddDiscountRuleCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddDiscountRuleCommand request, CancellationToken cancellationToken)
    {
        var ruleSet = await dbContext.DiscountRuleSets.Include(s => s.Rules)
            .FirstOrDefaultAsync(s => s.Id == request.DiscountRuleSetId, cancellationToken);

        if (ruleSet is null)
            return Result.Failure<Guid>(Error.NotFound("DiscountRuleSet.NotFound", $"Discount rule set '{request.DiscountRuleSetId}' was not found."));

        if (request.ItemId is { } itemId && !await dbContext.Items.AnyAsync(i => i.Id == itemId && i.IsActive, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("DiscountRule.InvalidItem", "The specified item does not exist or is deactivated."));

        if (request.ItemCategoryId is { } categoryId && !await dbContext.ItemCategories.AnyAsync(c => c.Id == categoryId && c.IsActive, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("DiscountRule.InvalidItemCategory", "The specified item category does not exist or is deactivated."));

        DiscountRule rule;

        try
        {
            rule = ruleSet.AddRule(
                request.Stage, request.ValueType, request.Value, request.ItemId, request.ItemCategoryId, request.MinimumQuantity, request.MinimumAmount);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("DiscountRule.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("DiscountRule.InactiveRuleSet", ex.Message));
        }

        unitOfWork.Repository<DiscountRuleSet>().Update(ruleSet);

        // EF infers a newly-added child of an already-tracked, pre-existing parent as Modified rather
        // than Added -- see AddTaxGroupMemberCommandHandler's identical line.
        dbContext.DiscountRules.Add(rule);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(rule.Id);
    }
}
