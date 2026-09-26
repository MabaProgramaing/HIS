using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Salespeople.Commands.CreateCommissionRule;

public sealed class CreateCommissionRuleCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateCommissionRuleCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateCommissionRuleCommand request, CancellationToken cancellationToken)
    {
        var salesperson = await dbContext.Salespeople.AsNoTracking().FirstOrDefaultAsync(s => s.Id == request.SalespersonId, cancellationToken);

        if (salesperson is null || !salesperson.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "CommissionRule.InvalidSalesperson", $"Salesperson must exist and be active (was {(salesperson is null ? "not found" : salesperson.Code)})."));

        var alreadyExists = await dbContext.CommissionRules.AsNoTracking()
            .AnyAsync(r => r.SalespersonId == request.SalespersonId && r.MinimumRevenue == request.MinimumRevenue, cancellationToken);

        if (alreadyExists)
            return Result.Failure<Guid>(Error.Conflict(
                "CommissionRule.AlreadyExists", $"'{salesperson.Code}' already has a commission rule at that minimum revenue threshold."));

        CommissionRule rule;

        try
        {
            rule = CommissionRule.Create(request.SalespersonId, request.MinimumRevenue, request.CommissionPercentage);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("CommissionRule.Invalid", ex.Message));
        }

        await unitOfWork.Repository<CommissionRule>().AddAsync(rule, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(rule.Id);
    }
}
