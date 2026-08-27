using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.FacilityBankAccounts.Commands.SetFacilityBankAccountActive;

public sealed class SetFacilityBankAccountActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetFacilityBankAccountActiveCommand, Result>
{
    public async Task<Result> Handle(SetFacilityBankAccountActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<FacilityBankAccount>();

        var account = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (account is null)
            return Result.Failure(Error.NotFound("FacilityBankAccount.NotFound", $"Facility bank account '{request.Id}' was not found."));

        if (request.IsActive)
            account.Activate();
        else
            account.Deactivate();

        repository.Update(account);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
