using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.FacilityBankAccounts.Commands.CreateFacilityBankAccount;

public sealed class CreateFacilityBankAccountCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateFacilityBankAccountCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateFacilityBankAccountCommand request, CancellationToken cancellationToken)
    {
        var facilityExists = await dbContext.Facilities.AsNoTracking()
            .AnyAsync(f => f.Id == request.FacilityId, cancellationToken);

        if (!facilityExists)
            return Result.Failure<Guid>(Error.Validation("FacilityBankAccount.InvalidFacility", "The specified facility does not exist."));

        var account = FacilityBankAccount.Create(request.FacilityId, request.BankName, request.AccountNumber, request.Iban);

        await unitOfWork.Repository<FacilityBankAccount>().AddAsync(account, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(account.Id);
    }
}
