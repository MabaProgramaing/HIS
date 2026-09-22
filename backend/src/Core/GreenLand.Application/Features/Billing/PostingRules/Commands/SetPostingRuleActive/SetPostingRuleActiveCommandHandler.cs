using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.PostingRules.Commands.SetPostingRuleActive;

public sealed class SetPostingRuleActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetPostingRuleActiveCommand, Result>
{
    public async Task<Result> Handle(SetPostingRuleActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PostingRule>();
        var rule = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (rule is null)
            return Result.Failure(Error.NotFound("PostingRule.NotFound", $"Posting rule '{request.Id}' was not found."));

        if (request.IsActive)
            rule.Reactivate();
        else
            rule.Deactivate();

        repository.Update(rule);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
