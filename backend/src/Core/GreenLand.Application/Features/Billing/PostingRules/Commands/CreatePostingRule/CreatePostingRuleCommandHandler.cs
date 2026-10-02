using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PostingRules.Commands.CreatePostingRule;

public sealed class CreatePostingRuleCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreatePostingRuleCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreatePostingRuleCommand request, CancellationToken cancellationToken)
    {
        var eventTaken = await dbContext.PostingRules.AsNoTracking().AnyAsync(r => r.Event == request.Event, cancellationToken);

        if (eventTaken)
            return Result.Failure<Guid>(Error.Conflict(
                "PostingRule.EventAlreadyConfigured", $"'{request.Event}' already has a posting rule -- update it instead of creating another."));

        var accountIds = new[] { request.DebitAccountId, request.CreditAccountId, request.TaxAccountId }
            .Where(id => id is not null).Select(id => id!.Value).Distinct().ToList();

        if (accountIds.Count > 0)
        {
            var accounts = await dbContext.Accounts.AsNoTracking()
                .Where(a => accountIds.Contains(a.Id))
                .Select(a => new { a.Id, a.IsActive, a.IsPostingAccount, a.Code })
                .ToListAsync(cancellationToken);

            if (accounts.Count != accountIds.Count)
                return Result.Failure<Guid>(Error.Validation("PostingRule.InvalidAccount", "One or more specified accounts do not exist."));

            var badAccount = accounts.FirstOrDefault(a => !a.IsPostingAccount || !a.IsActive);

            if (badAccount is not null)
                return Result.Failure<Guid>(Error.Validation(
                    "PostingRule.InvalidAccount", $"Account '{badAccount.Code}' must be an active posting account."));
        }

        PostingRule rule;

        try
        {
            rule = PostingRule.Create(request.Event, request.DebitAccountId, request.CreditAccountId, request.TaxAccountId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PostingRule.Invalid", ex.Message));
        }

        await unitOfWork.Repository<PostingRule>().AddAsync(rule, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(rule.Id);
    }
}
