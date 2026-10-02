using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Discounts.Commands.CreateDiscountRuleSet;

public sealed class CreateDiscountRuleSetCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateDiscountRuleSetCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateDiscountRuleSetCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        if (await dbContext.DiscountRuleSets.AsNoTracking().AnyAsync(s => s.Code == code, cancellationToken))
            return Result.Failure<Guid>(Error.Conflict("DiscountRuleSet.CodeTaken", $"Discount code '{code}' is already in use."));

        // A discount scoped to a retired party could never apply -- refuse it rather than create dead configuration.
        var partyError =
            request.CustomerId is { } customerId && !await dbContext.Customers.AnyAsync(c => c.Id == customerId && c.IsActive, cancellationToken) ? "customer"
            : request.CustomerGroupId is { } groupId && !await dbContext.CustomerGroups.AnyAsync(g => g.Id == groupId && g.IsActive, cancellationToken) ? "customer group"
            : request.SupplierId is { } supplierId && !await dbContext.BillingSuppliers.AnyAsync(s => s.Id == supplierId && s.IsActive, cancellationToken) ? "supplier"
            : request.ContractId is { } contractId && !await dbContext.Contracts.AnyAsync(c => c.Id == contractId && c.IsActive, cancellationToken) ? "contract"
            : null;

        if (partyError is not null)
            return Result.Failure<Guid>(Error.Validation("DiscountRuleSet.InvalidParty", $"The specified {partyError} does not exist or is deactivated."));

        DiscountRuleSet ruleSet;

        try
        {
            ruleSet = DiscountRuleSet.Create(
                request.Code, request.NameEn, request.NameAr, request.Kind, request.Direction, request.Application,
                request.EffectiveFrom, request.EffectiveTo, request.CustomerId, request.CustomerGroupId, request.SupplierId, request.ContractId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("DiscountRuleSet.Invalid", ex.Message));
        }

        await unitOfWork.Repository<DiscountRuleSet>().AddAsync(ruleSet, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(ruleSet.Id);
    }
}
