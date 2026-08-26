using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.Accounts.Commands.ReclassifyAccountCashFlow;

public sealed class ReclassifyAccountCashFlowCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<ReclassifyAccountCashFlowCommand, Result>
{
    public async Task<Result> Handle(ReclassifyAccountCashFlowCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Account>();

        var account = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (account is null)
            return Result.Failure(Error.NotFound("Account.NotFound", $"Account '{request.Id}' was not found."));

        try
        {
            account.Reclassify(request.IsCashAccount, request.CashFlowCategory);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("Account.Invalid", ex.Message));
        }

        repository.Update(account);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
