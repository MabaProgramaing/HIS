using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.Accounts.Commands.SetAccountActive;

public sealed class SetAccountActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetAccountActiveCommand, Result>
{
    public async Task<Result> Handle(SetAccountActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Account>();

        var account = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (account is null)
            return Result.Failure(Error.NotFound("Account.NotFound", $"Account '{request.Id}' was not found."));

        if (request.IsActive)
            account.Reactivate();
        else
            account.Deactivate();

        repository.Update(account);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
