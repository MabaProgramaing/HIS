using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.FacilityBankAccounts.Commands.UpdateFacilityBankAccount;

public sealed class UpdateFacilityBankAccountCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateFacilityBankAccountCommand, Result>
{
    public async Task<Result> Handle(UpdateFacilityBankAccountCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<FacilityBankAccount>();

        var account = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (account is null)
            return Result.Failure(Error.NotFound("FacilityBankAccount.NotFound", $"Facility bank account '{request.Id}' was not found."));

        account.Update(request.BankName, request.AccountNumber, request.Iban);

        repository.Update(account);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
