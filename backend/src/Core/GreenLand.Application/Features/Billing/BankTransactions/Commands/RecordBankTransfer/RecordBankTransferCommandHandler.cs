using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.BankTransactions.Commands.RecordBankTransfer;

public sealed class RecordBankTransferCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordBankTransferCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordBankTransferCommand request, CancellationToken cancellationToken)
    {
        var fromAccount = await dbContext.BankAccounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.FromBankAccountId, cancellationToken);

        if (fromAccount is null || !fromAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "BankTransfer.InvalidFromAccount", $"Source bank account must exist and be active (was {(fromAccount is null ? "not found" : fromAccount.Code)})."));

        var toAccount = await dbContext.BankAccounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.ToBankAccountId, cancellationToken);

        if (toAccount is null || !toAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "BankTransfer.InvalidToAccount", $"Destination bank account must exist and be active (was {(toAccount is null ? "not found" : toAccount.Code)})."));

        if (request.FromBankAccountId == request.ToBankAccountId)
            return Result.Failure<Guid>(Error.Validation("BankTransfer.SameAccount", "The source and destination bank accounts must be different."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<Guid>(Error.Validation("BankTransfer.NoBaseCurrency", "No base currency is configured yet."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "BankTransfer.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        if (fromAccount.CompanyId != toAccount.CompanyId)
            return Result.Failure<Guid>(Error.Validation(
                "BankTransfer.DifferentCompanies",
                "The two bank accounts belong to different companies -- record it as an intercompany loan or settlement instead."));

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.TransactionDate,
            request.Description ?? $"Transfer from {fromAccount.Name} to {toAccount.Name}",
            sourceType: "BankTransfer",
            sourceId: null);

        BankTransaction outbound;
        BankTransaction inbound;

        try
        {
            journalEntry.AddLine(JournalEntryLine.Create(toAccount.GlAccountId, request.Amount, 0m, baseCurrency.Code, 1m, request.Amount, 0m, companyId: fromAccount.CompanyId));
            journalEntry.AddLine(JournalEntryLine.Create(fromAccount.GlAccountId, 0m, request.Amount, baseCurrency.Code, 1m, 0m, request.Amount, companyId: fromAccount.CompanyId));

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            outbound = BankTransaction.Create(
                id => $"BTX-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.FromBankAccountId, BankTransactionType.TransferOut, request.Amount, request.TransactionDate,
                toAccount.GlAccountId, journalEntry.Id, request.Description ?? request.ReferenceNumber);

            inbound = BankTransaction.Create(
                id => $"BTX-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.ToBankAccountId, BankTransactionType.TransferIn, request.Amount, request.TransactionDate,
                fromAccount.GlAccountId, journalEntry.Id, request.Description ?? request.ReferenceNumber);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("BankTransfer.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("BankTransfer.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        await unitOfWork.Repository<BankTransaction>().AddAsync(outbound, cancellationToken);
        await unitOfWork.Repository<BankTransaction>().AddAsync(inbound, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(journalEntry.Id);
    }
}
