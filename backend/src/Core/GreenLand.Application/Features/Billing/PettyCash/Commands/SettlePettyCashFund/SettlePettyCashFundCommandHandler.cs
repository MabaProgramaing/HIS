using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PettyCash.Queries.GetPettyCashFundBalance;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PettyCash.Commands.SettlePettyCashFund;

public sealed class SettlePettyCashFundCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<SettlePettyCashFundCommand, Result<Guid?>>
{
    public async Task<Result<Guid?>> Handle(SettlePettyCashFundCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PettyCashFund>();
        var fund = await repository.GetByIdAsync(request.FundId, cancellationToken);

        if (fund is null)
            return Result.Failure<Guid?>(Error.Validation("PettyCashSettlement.InvalidFund", "The specified petty cash fund does not exist."));

        if (!fund.IsActive)
            return Result.Failure<Guid?>(Error.Validation("PettyCashSettlement.InactiveFund", "The specified petty cash fund is already deactivated."));

        var outstandingCount = await dbContext.PettyCashTransactions.AsNoTracking()
            .CountAsync(t => t.FundId == request.FundId && t.Type == PettyCashTransactionType.Expense && t.ReplenishmentTransactionId == null, cancellationToken);

        if (outstandingCount > 0)
            return Result.Failure<Guid?>(Error.Validation(
                "PettyCashSettlement.OutstandingExpenses", $"Replenish {outstandingCount} outstanding expense(s) before settling this fund."));

        var destinationAccount = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.DestinationAccountId, cancellationToken);

        if (destinationAccount is null || !destinationAccount.IsPostingAccount || !destinationAccount.IsActive)
            return Result.Failure<Guid?>(Error.Validation(
                "PettyCashSettlement.InvalidDestinationAccount", $"Destination account must be an active posting account (was {(destinationAccount is null ? "not found" : destinationAccount.Code)})."));

        var balance = await GetPettyCashFundBalanceQueryHandler.ComputeBalanceAsync(dbContext, request.FundId, cancellationToken);

        if (balance < 0)
            return Result.Failure<Guid?>(Error.Validation("PettyCashSettlement.NegativeBalance", "This fund has a negative balance and cannot be settled as-is."));

        Guid? transactionId = null;

        if (balance > 0)
        {
            var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

            if (baseCurrency is null)
                return Result.Failure<Guid?>(Error.Validation("PettyCashSettlement.NoBaseCurrency", "No base currency is configured yet."));

            var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

            if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
                return Result.Failure<Guid?>(Error.Validation(
                    "PettyCashSettlement.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

            var journalEntry = JournalEntry.Create(
                id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.FiscalPeriodId,
                request.SettlementDate,
                request.Description ?? $"Settlement of {fund.Name}",
                sourceType: "PettyCashSettlement",
                sourceId: null);

            PettyCashTransaction settlement;

            try
            {
                journalEntry.AddLine(JournalEntryLine.Create(request.DestinationAccountId, balance, 0m, baseCurrency.Code, 1m, balance, 0m, companyId: fund.CompanyId));
                journalEntry.AddLine(JournalEntryLine.Create(fund.FundAccountId, 0m, balance, baseCurrency.Code, 1m, 0m, balance, companyId: fund.CompanyId));

                journalEntry.SubmitForApproval();
                journalEntry.Approve();
                journalEntry.Post(dateTimeProvider.UtcNow);

                settlement = PettyCashTransaction.CreatePosted(
                    id => $"PCS-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                    request.FundId, PettyCashTransactionType.Settlement, balance, request.SettlementDate,
                    request.DestinationAccountId, journalEntry.Id, request.Description);
            }
            catch (InvalidOperationException ex)
            {
                return Result.Failure<Guid?>(Error.Validation("PettyCashSettlement.InvalidTransition", ex.Message));
            }
            catch (ArgumentException ex)
            {
                return Result.Failure<Guid?>(Error.Validation("PettyCashSettlement.Invalid", ex.Message));
            }

            await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
            await unitOfWork.Repository<PettyCashTransaction>().AddAsync(settlement, cancellationToken);
            transactionId = settlement.Id;
        }

        fund.Deactivate();
        repository.Update(fund);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(transactionId);
    }
}
