using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Cheques.Commands.RecordIncomingCheque;

public sealed class RecordIncomingChequeCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordIncomingChequeCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordIncomingChequeCommand request, CancellationToken cancellationToken)
    {
        var bankAccount = await dbContext.BankAccounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.BankAccountId, cancellationToken);

        if (bankAccount is null)
            return Result.Failure<Guid>(Error.Validation("Cheque.InvalidBankAccount", "The specified bank account does not exist."));

        if (!bankAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation("Cheque.InactiveBankAccount", "The specified bank account is deactivated."));

        var offsetAccount = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.OffsetAccountId, cancellationToken);

        if (offsetAccount is null || !offsetAccount.IsPostingAccount || !offsetAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "Cheque.InvalidOffsetAccount", $"Offset account must be an active posting account (was {(offsetAccount is null ? "not found" : offsetAccount.Code)})."));

        var chequeNumberTaken = await dbContext.Cheques.AsNoTracking()
            .AnyAsync(c => c.BankAccountId == request.BankAccountId && c.ChequeNumber == request.ChequeNumber, cancellationToken);

        if (chequeNumberTaken)
            return Result.Failure<Guid>(Error.Conflict("Cheque.ChequeNumberTaken", $"Cheque number '{request.ChequeNumber}' already exists for this bank account."));

        Cheque cheque;

        try
        {
            cheque = Cheque.CreateIncoming(
                id => $"CHQ-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.ChequeNumber, request.BankAccountId, request.PayerName, request.Amount, request.ReceivedDate, request.DueDate,
                request.OffsetAccountId, request.Description);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Cheque.Invalid", ex.Message));
        }

        await unitOfWork.Repository<Cheque>().AddAsync(cheque, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(cheque.Id);
    }
}
