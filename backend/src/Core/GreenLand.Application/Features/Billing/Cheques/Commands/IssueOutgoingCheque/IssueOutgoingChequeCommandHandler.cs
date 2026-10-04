using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Cheques.Commands.IssueOutgoingCheque;

public sealed class IssueOutgoingChequeCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<IssueOutgoingChequeCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(IssueOutgoingChequeCommand request, CancellationToken cancellationToken)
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
            request.IssueDate,
            request.Description ?? $"Cheque {request.ChequeNumber} to {request.PayeeName}",
            sourceType: "OutgoingCheque",
            sourceId: null);

        Cheque cheque;

        try
        {
            journalEntry.AddLine(JournalEntryLine.Create(request.OffsetAccountId, request.Amount, 0m, baseCurrency.Code, 1m, request.Amount, 0m, companyId: bankAccount.CompanyId));
            journalEntry.AddLine(JournalEntryLine.Create(bankAccount.GlAccountId, 0m, request.Amount, baseCurrency.Code, 1m, 0m, request.Amount, companyId: bankAccount.CompanyId));

            // Budget Control (spec §54): this entry is built here, so the pipeline never sees it; without this a
            // budgeted expense account could be overspent through this route.
            if (await BudgetControlCheck.FindFirstViolationAsync(dbContext, journalEntry, cancellationToken) is { } budgetViolation)
                return Result.Failure<Guid>(budgetViolation);

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            cheque = Cheque.CreateOutgoing(
                id => $"CHQ-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.ChequeNumber, request.BankAccountId, request.PayeeName, request.Amount, request.IssueDate, request.DueDate,
                request.OffsetAccountId, journalEntry.Id, request.Description);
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
        await unitOfWork.Repository<Cheque>().AddAsync(cheque, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(cheque.Id);
    }
}
