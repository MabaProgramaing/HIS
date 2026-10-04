using GreenLand.Application.Features.Billing.Currencies;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SupplierPayments.Commands.RefundSupplierCredit;

/// <summary>Mirrors <c>RefundCustomerCreditCommandHandler</c> for the AP side, debit/credit
/// swapped the same way the advance-recording commands already swap them: Dr the caller-chosen cash
/// account (cash coming back in), Cr the advance's own prepaid-asset account (drawing it down).</summary>
public sealed class RefundSupplierCreditCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RefundSupplierCreditCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RefundSupplierCreditCommand request, CancellationToken cancellationToken)
    {
        var payment = await dbContext.SupplierPayments
            .Include(p => p.CreditApplications)
            .Include(p => p.Refunds)
            .FirstOrDefaultAsync(p => p.Id == request.SupplierPaymentId, cancellationToken);

        if (payment is null)
            return Result.Failure<Guid>(Error.NotFound("SupplierRefund.NotFound", $"Supplier payment '{request.SupplierPaymentId}' was not found."));

        if (payment.Status != SupplierPaymentStatus.Posted)
            return Result.Failure<Guid>(Error.Validation("SupplierRefund.PaymentNotPosted", $"Payment '{payment.Number}' is {payment.Status}, not Posted."));

        if (payment.AdvanceAccountId is null)
            return Result.Failure<Guid>(Error.Validation("SupplierRefund.NoAdvanceAccount", $"Payment '{payment.Number}' has no unapplied advance to refund."));

        if (request.Amount > payment.RemainingCredit)
            return Result.Failure<Guid>(Error.Validation(
                "SupplierRefund.ExceedsRemainingCredit", $"Cannot refund {request.Amount} -- only {payment.RemainingCredit} of credit remains on payment '{payment.Number}'."));

        var cashAccount = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.CashAccountId, cancellationToken);

        if (cashAccount is null || !cashAccount.IsPostingAccount || !cashAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "SupplierRefund.InvalidCashAccount", $"Cash account must be an active posting account (was {(cashAccount is null ? "not found" : cashAccount.Code)})."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<Guid>(Error.Validation("SupplierRefund.NoBaseCurrency", "No base currency is configured yet."));

        // The cash goes back in the advance's currency at today's rate; the advance clears at the rate it came in at.
        var currency = await DocumentCurrencies.ResolveAsync(
            dbContext, payment.CurrencyCode, request.ExchangeRate, request.EntryDate, cancellationToken, ExchangeRateType.Selling);

        if (currency.IsFailure)
            return Result.Failure<Guid>(currency.FirstError);

        var money = currency.Value;
        var cashBase = money.ToBase(request.Amount);
        var advanceBase = payment.CurrencyCode is null ? request.Amount : money.RoundBase(request.Amount * payment.ExchangeRate);
        var gain = cashBase - advanceBase;
        (Guid LossAccountId, Guid GainAccountId) exchangeAccounts = default;

        if (gain != 0)
        {
            var accounts = await DocumentCurrencies.ExchangeDifferenceAccountsAsync(dbContext, cancellationToken);

            if (accounts.IsFailure)
                return Result.Failure<Guid>(accounts.FirstError);

            exchangeAccounts = accounts.Value;
        }

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "SupplierRefund.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.EntryDate,
            request.Description ?? $"Refund of credit from {payment.Number}",
            sourceType: "SupplierRefund",
            sourceId: payment.Id);

        try
        {
            journalEntry.AddLine(JournalEntryLine.Create(request.CashAccountId, request.Amount, 0m, money.Currency.Code, money.Currency.Rate, cashBase, 0m, companyId: payment.CompanyId, branchId: payment.BranchId));
            journalEntry.AddLine(JournalEntryLine.Create(payment.AdvanceAccountId.Value, 0m, request.Amount, money.Currency.Code, payment.ExchangeRate, 0m, advanceBase, companyId: payment.CompanyId, branchId: payment.BranchId));
            DocumentCurrencies.AddExchangeDifference(journalEntry, gain, exchangeAccounts, baseCurrency.Code, payment.CompanyId, payment.BranchId);

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            payment.RefundCredit(request.CashAccountId, request.Amount);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("SupplierRefund.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("SupplierRefund.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        unitOfWork.Repository<SupplierPayment>().Update(payment);

        // See ApplySupplierCreditCommandHandler's identical line for why this is needed: EF infers a
        // newly-added child of an already-tracked, pre-existing parent as Modified rather than Added.
        dbContext.SupplierPaymentRefunds.Add(payment.Refunds.Last());

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(journalEntry.Id);
    }
}
