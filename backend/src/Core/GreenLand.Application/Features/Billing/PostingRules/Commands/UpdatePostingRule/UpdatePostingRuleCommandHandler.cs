using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PostingRules.Commands.UpdatePostingRule;

public sealed class UpdatePostingRuleCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<UpdatePostingRuleCommand, Result>
{
    public async Task<Result> Handle(UpdatePostingRuleCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PostingRule>();
        var rule = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (rule is null)
            return Result.Failure(Error.NotFound("PostingRule.NotFound", $"Posting rule '{request.Id}' was not found."));

        var accountIds = new[] { request.DebitAccountId, request.CreditAccountId, request.TaxAccountId }
            .Where(id => id is not null).Select(id => id!.Value).Distinct().ToList();

        if (accountIds.Count > 0)
        {
            var accounts = await dbContext.Accounts.AsNoTracking()
                .Where(a => accountIds.Contains(a.Id))
                .Select(a => new { a.Id, a.IsActive, a.IsPostingAccount, a.Code })
                .ToListAsync(cancellationToken);

            if (accounts.Count != accountIds.Count)
                return Result.Failure(Error.Validation("PostingRule.InvalidAccount", "One or more specified accounts do not exist."));

            var badAccount = accounts.FirstOrDefault(a => !a.IsPostingAccount || !a.IsActive);

            if (badAccount is not null)
                return Result.Failure(Error.Validation(
                    "PostingRule.InvalidAccount", $"Account '{badAccount.Code}' must be an active posting account."));
        }

        try
        {
            rule.SetAccounts(request.DebitAccountId, request.CreditAccountId, request.TaxAccountId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("PostingRule.Invalid", ex.Message));
        }

        repository.Update(rule);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
