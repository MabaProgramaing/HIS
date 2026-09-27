using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Currencies;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerPayment;

/// <summary>Builds and posts a single Journal Entry (Dr Cash for the total, one Cr Receivable line
/// per allocated invoice) and applies each allocation to its invoice (Posted/PartiallyPaid ->
/// PartiallyPaid/Paid) in one call. The entry's SourceId only references a single invoice when
/// there's exactly one allocation -- with several allocations there's no single invoice left to
/// point at, so it's left null rather than picking one arbitrarily and implying it's the only one. In a foreign
/// currency the cash is converted at the payment-date rate while each invoice's receivable is cleared at the rate the
/// invoice was booked at; the difference is the realized exchange gain or loss (spec §46), posted to the accounts of
/// the "ExchangeDifferenceRealized" posting rule.</summary>
public sealed class RecordCustomerPaymentCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordCustomerPaymentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordCustomerPaymentCommand request, CancellationToken cancellationToken)
    {
        var customer = await dbContext.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == request.CustomerId, cancellationToken);

        if (customer is null)
            return Result.Failure<Guid>(Error.Validation("CustomerPayment.InvalidCustomer", "The specified customer does not exist."));

        if (!customer.IsActive)
            return Result.Failure<Guid>(Error.Validation("CustomerPayment.InactiveCustomer", "The specified customer is deactivated."));

        var cashAccount = await dbContext.Accounts.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == request.CashAccountId, cancellationToken);

        if (cashAccount is null)
            return Result.Failure<Guid>(Error.Validation("CustomerPayment.InvalidCashAccount", "The specified cash account does not exist."));

        if (!cashAccount.IsPostingAccount || !cashAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "CustomerPayment.InvalidCashAccount", $"Account '{cashAccount.Code}' must be an active posting account."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "CustomerPayment.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var invoiceIds = request.Allocations.Select(a => a.SalesInvoiceId).ToList();
        var invoices = await dbContext.SalesInvoices.Where(i => invoiceIds.Contains(i.Id)).ToListAsync(cancellationToken);

        if (invoices.Count != invoiceIds.Count)
            return Result.Failure<Guid>(Error.Validation("CustomerPayment.InvalidInvoice", "One or more specified invoices do not exist."));

        var invoicesById = invoices.ToDictionary(i => i.Id);

        // Cash rounding: what each invoice is actually settled for, which is its whole balance when the cash handed over
        // is within the smallest coin of it.
        var cashIncrement = request.ApplyCashRounding
            ? await dbContext.RoundingPolicies.AsNoTracking().Select(p => p.CashRoundingIncrement).FirstOrDefaultAsync(cancellationToken)
            : null;

        if (request.ApplyCashRounding && cashIncrement is null)
            return Result.Failure<Guid>(Error.Validation("CustomerPayment.NoCashRounding", "No cash rounding increment is configured in the rounding policy."));

        var settled = request.Allocations.ToDictionary(
            a => a.SalesInvoiceId,
            a => cashIncrement is { } coin && invoicesById.TryGetValue(a.SalesInvoiceId, out var i) && i.Balance != a.Amount
                && Math.Abs(i.Balance - a.Amount) < coin
                ? i.Balance
                : a.Amount);

        foreach (var allocation in request.Allocations.Select(a => a with { Amount = settled[a.SalesInvoiceId] }))
        {
            var invoice = invoicesById[allocation.SalesInvoiceId];

            if (invoice.CustomerId != request.CustomerId)
                return Result.Failure<Guid>(Error.Validation(
                    "CustomerPayment.InvoiceCustomerMismatch", $"Invoice '{invoice.Number}' does not belong to the specified customer."));

            if (invoice.Status is not (SalesInvoiceStatus.Posted or SalesInvoiceStatus.PartiallyPaid))
                return Result.Failure<Guid>(Error.Validation(
                    "CustomerPayment.InvoiceNotPosted", $"Cannot record a payment against invoice '{invoice.Number}' in {invoice.Status} status -- it must be Posted or PartiallyPaid."));

            if (allocation.Amount > invoice.Balance)
                return Result.Failure<Guid>(Error.Validation(
                    "CustomerPayment.ExceedsBalance", $"Payment of {allocation.Amount} against invoice '{invoice.Number}' would exceed its remaining balance of {invoice.Balance}."));
        }

        var baseCurrencyCode = await dbContext.Currencies.AsNoTracking()
            .Where(c => c.IsBaseCurrency).Select(c => c.Code).FirstOrDefaultAsync(cancellationToken);
        var invoiceCurrencies = invoices.Select(i => i.CurrencyCode ?? baseCurrencyCode).Distinct().ToList();

        if (invoiceCurrencies.Count > 1)
            return Result.Failure<Guid>(Error.Validation(
                "CustomerPayment.MixedCurrencies", $"One payment moves in one currency, but these invoices are in {string.Join(", ", invoiceCurrencies)}."));

        var currency = await DocumentCurrencies.ResolveAsync(dbContext, invoiceCurrencies[0], request.ExchangeRate, request.PaymentDate, cancellationToken, ExchangeRateType.Buying);

        if (currency.IsFailure)
            return Result.Failure<Guid>(currency.FirstError);

        var money = currency.Value;

        // A payment is one company's receipt/disbursement; invoices of different companies are paid separately.
        var companies = invoices.Select(i => i.CompanyId).Distinct().ToList();

        if (companies.Count > 1)
            return Result.Failure<Guid>(Error.Validation(
                "CustomerPayment.MixedCompanies", "One payment belongs to one company, but these invoices belong to different companies."));

        var companyId = companies[0];

        if (await Branches.BranchChecks.InvalidAsync(dbContext, request.BranchId, "CustomerPayment", cancellationToken) is { } badBranch)
            return Result.Failure<Guid>(badBranch);
        var totalAmount = request.Allocations.Sum(a => a.Amount);
        var cashBase = money.ToBase(totalAmount);
        var baseShares = request.Allocations.ToDictionary(
            a => a.SalesInvoiceId, a => invoicesById[a.SalesInvoiceId].BaseShareOf(settled[a.SalesInvoiceId], x => money.RoundBase(x)));

        // Settled for more than the cash handed over: the shortfall is a rounding loss (a surplus, a gain).
        var rounding = settled.Values.Sum() - totalAmount;
        var roundingBase = money.ToBase(rounding);
        (Guid LossAccountId, Guid GainAccountId) roundingAccounts = default;

        if (rounding != 0)
        {
            var rule = await dbContext.PostingRules.AsNoTracking()
                .FirstOrDefaultAsync(r => r.Event == PostingRuleEvents.CashRoundingDifference && r.IsActive, cancellationToken);

            if (rule?.DebitAccountId is not { } loss || rule.CreditAccountId is not { } gain)
                return Result.Failure<Guid>(Error.Validation(
                    "CustomerPayment.NoCashRoundingAccounts",
                    $"This payment rounds cash, but no active '{PostingRuleEvents.CashRoundingDifference}' posting rule configures both the shortfall (debit) and excess (credit) accounts."));

            roundingAccounts = (loss, gain);
        }

        // Received more base currency than the receivable carried for what was settled: a gain.
        var exchangeDifference = cashBase + roundingBase - baseShares.Values.Sum();
        (Guid LossAccountId, Guid GainAccountId) exchangeAccounts = default;

        if (exchangeDifference != 0)
        {
            var accounts = await DocumentCurrencies.ExchangeDifferenceAccountsAsync(dbContext, cancellationToken);

            if (accounts.IsFailure)
                return Result.Failure<Guid>(accounts.FirstError);

            exchangeAccounts = accounts.Value;
        }

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.PaymentDate,
            request.Allocations.Count == 1
                ? $"Payment received for invoice {invoicesById[request.Allocations[0].SalesInvoiceId].Number}"
                : $"Payment received across {request.Allocations.Count} invoices",
            sourceType: "CustomerPayment",
            sourceId: request.Allocations.Count == 1 ? request.Allocations[0].SalesInvoiceId : null);

        // The same external reference cannot be recorded twice for the same customer (spec §102 duplicate payment).
        // Only a live payment counts: a cancelled one was undone, so its reference is free to reuse.
        if (GreenLand.Domain.Common.ExternalReferenceKey.Normalize(request.PaymentReference) is { } referenceKey)
        {
            var existing = await dbContext.CustomerPayments.AsNoTracking()
                .Where(p => p.CustomerId == request.CustomerId && p.PaymentReferenceKey == referenceKey && p.Status != CustomerPaymentStatus.Cancelled)
                .Select(p => p.Number)
                .FirstOrDefaultAsync(cancellationToken);

            if (existing is not null)
            {
                return Result.Failure<Guid>(Error.Conflict(
                    "CustomerPayment.DuplicatePaymentReference",
                    $"Reference '{request.PaymentReference!.Trim()}' is already recorded as {existing}."));
            }
        }

        CustomerPayment payment;

        try
        {
            journalEntry.AddLine(JournalEntryLine.Create(
                request.CashAccountId, totalAmount, 0m, money.Currency.Code, money.Currency.Rate, cashBase, 0m, companyId: companyId, branchId: request.BranchId));

            foreach (var allocation in request.Allocations)
            {
                var invoice = invoicesById[allocation.SalesInvoiceId];
                journalEntry.AddLine(JournalEntryLine.Create(
                    invoice.ReceivableAccountId, 0m, settled[invoice.Id], money.Currency.Code, invoice.ExchangeRate, 0m, baseShares[invoice.Id], companyId: companyId, branchId: request.BranchId));
            }

            if (rounding > 0)
                journalEntry.AddLine(JournalEntryLine.Create(
                    roundingAccounts.LossAccountId, rounding, 0m, money.Currency.Code, money.Currency.Rate, roundingBase, 0m, "Cash rounding", companyId: companyId, branchId: request.BranchId));
            else if (rounding < 0)
                journalEntry.AddLine(JournalEntryLine.Create(
                    roundingAccounts.GainAccountId, 0m, -rounding, money.Currency.Code, money.Currency.Rate, 0m, -roundingBase, "Cash rounding", companyId: companyId, branchId: request.BranchId));

            DocumentCurrencies.AddExchangeDifference(journalEntry, exchangeDifference, exchangeAccounts, money.BaseCurrency.Code, companyId, request.BranchId);

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            payment = CustomerPayment.Create(
                id => $"RCPT-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.CustomerId, request.FiscalPeriodId, request.PaymentDate,
                request.CashAccountId, journalEntry.Id, request.Description, paymentReference: request.PaymentReference,
                currency: money.Currency, companyId: companyId);
            payment.AssignBranch(request.BranchId);

            foreach (var allocation in request.Allocations)
            {
                var baseShare = baseShares[allocation.SalesInvoiceId];
                payment.AddAllocation(allocation.SalesInvoiceId, settled[allocation.SalesInvoiceId], baseShare);
                invoicesById[allocation.SalesInvoiceId].ApplyPayment(settled[allocation.SalesInvoiceId], baseShare);
            }

            payment.RecordCashRounding(rounding);
            payment.RecordRealizedExchangeDifference(exchangeDifference);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("CustomerPayment.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("CustomerPayment.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        await unitOfWork.Repository<CustomerPayment>().AddAsync(payment, cancellationToken);

        foreach (var invoice in invoices)
            unitOfWork.Repository<SalesInvoice>().Update(invoice);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(payment.Id);
    }
}
