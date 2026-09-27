using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Cheques.Commands.DepositIncomingCheque;

public sealed class DepositIncomingChequeCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<DepositIncomingChequeCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(DepositIncomingChequeCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Cheque>();
        var cheque = await repository.GetByIdAsync(request.ChequeId, cancellationToken);

        if (cheque is null)
            return Result.Failure<Guid>(Error.NotFound("Cheque.NotFound", $"Cheque '{request.ChequeId}' was not found."));

        if (cheque.Direction != ChequeDirection.Incoming)
            return Result.Failure<Guid>(Error.Validation("Cheque.NotIncoming", "Only an incoming cheque can be deposited."));

        var bankAccount = await dbContext.BankAccounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == cheque.BankAccountId, cancellationToken);

        if (bankAccount is null || !bankAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation("Cheque.InactiveBankAccount", "The cheque's bank account is missing or deactivated."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<Guid>(Error.Validation("Cheque.NoBaseCurrency", "No base currency is configured yet."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "Cheque.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.DepositDate,
            $"Deposit of cheque {cheque.ChequeNumber} from {cheque.CounterpartyName}",
            sourceType: "IncomingCheque",
            sourceId: null);

        try
        {
            journalEntry.AddLine(JournalEntryLine.Create(bankAccount.GlAccountId, cheque.Amount, 0m, baseCurrency.Code, 1m, cheque.Amount, 0m, companyId: bankAccount.CompanyId));
            journalEntry.AddLine(JournalEntryLine.Create(cheque.OffsetAccountId, 0m, cheque.Amount, baseCurrency.Code, 1m, 0m, cheque.Amount, companyId: bankAccount.CompanyId));

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            cheque.Deposit(journalEntry.Id);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Cheque.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Cheque.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        repository.Update(cheque);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(journalEntry.Id);
    }
}
