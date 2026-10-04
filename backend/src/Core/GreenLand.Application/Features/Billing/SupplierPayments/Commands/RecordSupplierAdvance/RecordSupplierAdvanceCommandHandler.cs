using GreenLand.Application.Features.Billing.Currencies;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SupplierPayments.Commands.RecordSupplierAdvance;

/// <summary>Mirrors <c>RecordCustomerAdvanceCommandHandler</c> for the AP side, with debit/credit
/// swapped the same way <c>RecordSupplierPaymentCommandHandler</c> already swaps them relative to
/// its AR counterpart: Dr the advance account (a prepaid asset -- money paid ahead of an invoice),
/// Cr Cash.</summary>
public sealed class RecordSupplierAdvanceCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordSupplierAdvanceCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordSupplierAdvanceCommand request, CancellationToken cancellationToken)
    {
        var supplier = await dbContext.BillingSuppliers.AsNoTracking().FirstOrDefaultAsync(s => s.Id == request.SupplierId, cancellationToken);

        if (supplier is null)
            return Result.Failure<Guid>(Error.Validation("SupplierAdvance.InvalidSupplier", "The specified supplier does not exist."));

        if (!supplier.IsActive)
            return Result.Failure<Guid>(Error.Validation("SupplierAdvance.InactiveSupplier", "The specified supplier is deactivated."));

        if (supplier.ProcurementStatus != SupplierProcurementStatus.Approved)
        {
            return Result.Failure<Guid>(Error.Validation(
                "SupplierAdvance.SupplierNotApproved",
                $"Supplier '{supplier.Code}' is {supplier.ProcurementStatus}: {supplier.ProcurementStatusReason}"));
        }

        var cashAccount = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.CashAccountId, cancellationToken);

        if (cashAccount is null || !cashAccount.IsPostingAccount || !cashAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "SupplierAdvance.InvalidCashAccount", $"Cash account must be an active posting account (was {(cashAccount is null ? "not found" : cashAccount.Code)})."));

        var advanceAccount = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.AdvanceAccountId, cancellationToken);

        if (advanceAccount is null || !advanceAccount.IsPostingAccount || !advanceAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "SupplierAdvance.InvalidAdvanceAccount", $"Advance account must be an active posting account (was {(advanceAccount is null ? "not found" : advanceAccount.Code)})."));

        if (request.AdvanceAccountId == request.CashAccountId)
            return Result.Failure<Guid>(Error.Validation("SupplierAdvance.SameAccount", "The advance account must be different from the cash account."));

        var currency = await DocumentCurrencies.ResolveAsync(
            dbContext, request.CurrencyCode, request.ExchangeRate, request.PaymentDate, cancellationToken, ExchangeRateType.Selling);

        if (currency.IsFailure)
            return Result.Failure<Guid>(currency.FirstError);

        var money = currency.Value;
        var baseAmount = money.ToBase(request.Amount);

        if (request.CompanyId is { } companyId
            && !await dbContext.Companies.AsNoTracking().AnyAsync(c => c.Id == companyId && c.IsActive, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation("SupplierPayment.InvalidCompany", "The specified company does not exist or is deactivated."));
        }

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "SupplierAdvance.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        if (await Branches.BranchChecks.InvalidAsync(dbContext, request.BranchId, "SupplierPayment", cancellationToken) is { } badBranch)
            return Result.Failure<Guid>(badBranch);

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.PaymentDate,
            request.Description ?? $"Advance paid to {supplier.Name}",
            sourceType: "SupplierAdvance",
            sourceId: null);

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
                    "SupplierAdvance.DuplicatePaymentReference",
                    $"Reference '{request.PaymentReference!.Trim()}' is already recorded as {existing}."));
            }
        }

        SupplierPayment payment;

        try
        {
            journalEntry.AddLine(JournalEntryLine.Create(request.AdvanceAccountId, request.Amount, 0m, money.Currency.Code, money.Currency.Rate, baseAmount, 0m, companyId: request.CompanyId, branchId: request.BranchId));
            journalEntry.AddLine(JournalEntryLine.Create(request.CashAccountId, 0m, request.Amount, money.Currency.Code, money.Currency.Rate, 0m, baseAmount, companyId: request.CompanyId, branchId: request.BranchId));

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            payment = SupplierPayment.Create(
                id => $"PMT-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.SupplierId, request.FiscalPeriodId, request.PaymentDate,
                request.CashAccountId, journalEntry.Id, request.Description, unappliedAmount: request.Amount, advanceAccountId: request.AdvanceAccountId, companyId: request.CompanyId,
                paymentReference: request.PaymentReference, currency: money.Currency);

            payment.AssignBranch(request.BranchId);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("SupplierAdvance.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("SupplierAdvance.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        await unitOfWork.Repository<SupplierPayment>().AddAsync(payment, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(payment.Id);
    }
}
