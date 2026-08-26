using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.BankAccounts.Commands.SetBankAccountActive;

public sealed class SetBankAccountActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetBankAccountActiveCommand, Result>
{
    public async Task<Result> Handle(SetBankAccountActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<BankAccount>();

        var bankAccount = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (bankAccount is null)
            return Result.Failure(Error.NotFound("BankAccount.NotFound", $"Bank account '{request.Id}' was not found."));

        if (request.IsActive)
            bankAccount.Reactivate();
        else
            bankAccount.Deactivate();

        repository.Update(bankAccount);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
