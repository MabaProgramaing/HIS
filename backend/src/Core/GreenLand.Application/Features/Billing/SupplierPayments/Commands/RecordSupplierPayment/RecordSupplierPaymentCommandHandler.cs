using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Currencies;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SupplierPayments.Commands.RecordSupplierPayment;

/// <summary>The AP mirror of RecordCustomerPaymentCommandHandler: one Cr Cash line for the total,
/// one Dr Payable line per allocated invoice, each payable cleared at its invoice's own rate and the cash at the
/// payment-date rate, the difference being the realized exchange gain or loss (spec §46).</summary>
public sealed class RecordSupplierPaymentCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordSupplierPaymentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordSupplierPaymentCommand request, CancellationToken cancellationToken)
    {
        var supplier = await dbContext.BillingSuppliers.AsNoTracking().FirstOrDefaultAsync(s => s.Id == request.SupplierId, cancellationToken);

        if (supplier is null)
            return Result.Failure<Guid>(Error.Validation("SupplierPayment.InvalidSupplier", "The specified supplier does not exist."));

        if (!supplier.IsActive)
            return Result.Failure<Guid>(Error.Validation("SupplierPayment.InactiveSupplier", "The specified supplier is deactivated."));

        if (supplier.ProcurementStatus != SupplierProcurementStatus.Approved)
        {
            return Result.Failure<Guid>(Error.Validation(
                "SupplierPayment.SupplierNotApproved",
                $"Supplier '{supplier.Code}' is {supplier.ProcurementStatus}: {supplier.ProcurementStatusReason}"));
        }

        var cashAccount = await dbContext.Accounts.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == request.CashAccountId, cancellationToken);

        if (cashAccount is null)
            return Result.Failure<Guid>(Error.Validation("SupplierPayment.InvalidCashAccount", "The specified cash account does not exist."));

        if (!cashAccount.IsPostingAccount || !cashAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "SupplierPayment.InvalidCashAccount", $"Account '{cashAccount.Code}' must be an active posting account."));


        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "SupplierPayment.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var invoiceIds = request.Allocations.Select(a => a.PurchaseInvoiceId).ToList();
        var invoices = await dbContext.PurchaseInvoices.Where(i => invoiceIds.Contains(i.Id)).ToListAsync(cancellationToken);

        if (invoices.Count != invoiceIds.Count)
            return Result.Failure<Guid>(Error.Validation("SupplierPayment.InvalidInvoice", "One or more specified invoices do not exist."));

        var invoicesById = invoices.ToDictionary(i => i.Id);

        foreach (var allocation in request.Allocations)
        {
            var invoice = invoicesById[allocation.PurchaseInvoiceId];

            if (invoice.SupplierId != request.SupplierId)
                return Result.Failure<Guid>(Error.Validation(
                    "SupplierPayment.InvoiceSupplierMismatch", $"Invoice '{invoice.Number}' does not belong to the specified supplier."));

            if (invoice.Status is not (PurchaseInvoiceStatus.Posted or PurchaseInvoiceStatus.PartiallyPaid))
                return Result.Failure<Guid>(Error.Validation(
                    "SupplierPayment.InvoiceNotPosted", $"Cannot record a payment against invoice '{invoice.Number}' in {invoice.Status} status -- it must be Posted or PartiallyPaid."));

            if (allocation.Amount > invoice.Balance)
                return Result.Failure<Guid>(Error.Validation(
                    "SupplierPayment.ExceedsBalance", $"Payment of {allocation.Amount} against invoice '{invoice.Number}' would exceed its remaining balance of {invoice.Balance}."));
        }

        var baseCurrencyCode = await dbContext.Currencies.AsNoTracking()
            .Where(c => c.IsBaseCurrency).Select(c => c.Code).FirstOrDefaultAsync(cancellationToken);
        var invoiceCurrencies = invoices.Select(i => i.CurrencyCode ?? baseCurrencyCode).Distinct().ToList();

        if (invoiceCurrencies.Count > 1)
            return Result.Failure<Guid>(Error.Validation(
                "SupplierPayment.MixedCurrencies", $"One payment moves in one currency, but these invoices are in {string.Join(", ", invoiceCurrencies)}."));

        var currency = await DocumentCurrencies.ResolveAsync(dbContext, invoiceCurrencies[0], request.ExchangeRate, request.PaymentDate, cancellationToken, ExchangeRateType.Selling);

        if (currency.IsFailure)
            return Result.Failure<Guid>(currency.FirstError);

        var money = currency.Value;

        // A payment is one company's receipt/disbursement; invoices of different companies are paid separately.
        var companies = invoices.Select(i => i.CompanyId).Distinct().ToList();

        if (companies.Count > 1)
            return Result.Failure<Guid>(Error.Validation(
                "SupplierPayment.MixedCompanies", "One payment belongs to one company, but these invoices belong to different companies."));

        var companyId = companies[0];

        if (await Branches.BranchChecks.InvalidAsync(dbContext, request.BranchId, "SupplierPayment", cancellationToken) is { } badBranch)
            return Result.Failure<Guid>(badBranch);
        var totalAmount = request.Allocations.Sum(a => a.Amount);
        var cashBase = money.ToBase(totalAmount);
        var baseShares = request.Allocations.ToDictionary(
            a => a.PurchaseInvoiceId, a => invoicesById[a.PurchaseInvoiceId].BaseShareOf(a.Amount, x => money.RoundBase(x)));

        // Paid out less base currency than the payable carried for what was settled: a gain.
        var exchangeDifference = baseShares.Values.Sum() - cashBase;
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
                ? $"Payment made for invoice {invoicesById[request.Allocations[0].PurchaseInvoiceId].Number}"
                : $"Payment made across {request.Allocations.Count} invoices",
            sourceType: "SupplierPayment",
            sourceId: request.Allocations.Count == 1 ? request.Allocations[0].PurchaseInvoiceId : null);

        // The same external reference cannot be recorded twice for the same supplier (spec §102 duplicate payment).
        // Only a live payment counts: a cancelled one was undone, so its reference is free to reuse.
        if (GreenLand.Domain.Common.ExternalReferenceKey.Normalize(request.PaymentReference) is { } referenceKey)
        {
            var existing = await dbContext.SupplierPayments.AsNoTracking()
                .Where(p => p.SupplierId == request.SupplierId && p.PaymentReferenceKey == referenceKey && p.Status != SupplierPaymentStatus.Cancelled)
                .Select(p => p.Number)
                .FirstOrDefaultAsync(cancellationToken);

            if (existing is not null)
            {
                return Result.Failure<Guid>(Error.Conflict(
                    "SupplierPayment.DuplicatePaymentReference",
                    $"Reference '{request.PaymentReference!.Trim()}' is already recorded as {existing}."));
            }
        }

        SupplierPayment payment;

        try
        {
            foreach (var allocation in request.Allocations)
            {
                var invoice = invoicesById[allocation.PurchaseInvoiceId];
                journalEntry.AddLine(JournalEntryLine.Create(
                    invoice.PayableAccountId, allocation.Amount, 0m, money.Currency.Code, invoice.ExchangeRate, baseShares[invoice.Id], 0m, companyId: companyId, branchId: request.BranchId));
            }

            journalEntry.AddLine(JournalEntryLine.Create(
                request.CashAccountId, 0m, totalAmount, money.Currency.Code, money.Currency.Rate, 0m, cashBase, companyId: companyId, branchId: request.BranchId));

            DocumentCurrencies.AddExchangeDifference(journalEntry, exchangeDifference, exchangeAccounts, money.BaseCurrency.Code, companyId, request.BranchId);

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            payment = SupplierPayment.Create(
                id => $"PMT-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.SupplierId, request.FiscalPeriodId, request.PaymentDate,
                request.CashAccountId, journalEntry.Id, request.Description, paymentReference: request.PaymentReference,
                currency: money.Currency, companyId: companyId);
            payment.AssignBranch(request.BranchId);

            foreach (var allocation in request.Allocations)
            {
                var baseShare = baseShares[allocation.PurchaseInvoiceId];
                payment.AddAllocation(allocation.PurchaseInvoiceId, allocation.Amount, baseShare);
                invoicesById[allocation.PurchaseInvoiceId].ApplyPayment(allocation.Amount, baseShare);
            }

            payment.RecordRealizedExchangeDifference(exchangeDifference);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("SupplierPayment.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("SupplierPayment.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        await unitOfWork.Repository<SupplierPayment>().AddAsync(payment, cancellationToken);

        foreach (var invoice in invoices)
            unitOfWork.Repository<PurchaseInvoice>().Update(invoice);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(payment.Id);
    }
}
