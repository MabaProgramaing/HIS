using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.BankReconciliations.Commands.CreateBankReconciliation;

public sealed class CreateBankReconciliationCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateBankReconciliationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateBankReconciliationCommand request, CancellationToken cancellationToken)
    {
        var bankAccount = await dbContext.BankAccounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.BankAccountId, cancellationToken);

        if (bankAccount is null)
            return Result.Failure<Guid>(Error.Validation("BankReconciliation.InvalidBankAccount", "The specified bank account does not exist."));

        BankReconciliation reconciliation;

        try
        {
            reconciliation = BankReconciliation.Create(request.BankAccountId, request.StatementDate, request.StatementEndingBalance);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("BankReconciliation.Invalid", ex.Message));
        }

        await unitOfWork.Repository<BankReconciliation>().AddAsync(reconciliation, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(reconciliation.Id);
    }
}
