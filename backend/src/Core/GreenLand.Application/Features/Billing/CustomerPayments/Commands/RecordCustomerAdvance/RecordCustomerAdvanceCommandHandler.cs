using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerAdvance;

/// <summary>Builds and posts a two-line Journal Entry (Dr Cash, Cr the caller-chosen advance
/// account) and records a <see cref="CustomerPayment"/> whose entire <see cref="CustomerPayment.Amount"/>
/// is <see cref="CustomerPayment.UnappliedAmount"/> -- no invoice is touched.</summary>
public sealed class RecordCustomerAdvanceCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordCustomerAdvanceCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordCustomerAdvanceCommand request, CancellationToken cancellationToken)
    {
        var customer = await dbContext.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == request.CustomerId, cancellationToken);

        if (customer is null)
            return Result.Failure<Guid>(Error.Validation("CustomerAdvance.InvalidCustomer", "The specified customer does not exist."));

        if (!customer.IsActive)
            return Result.Failure<Guid>(Error.Validation("CustomerAdvance.InactiveCustomer", "The specified customer is deactivated."));

        var cashAccount = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.CashAccountId, cancellationToken);

        if (cashAccount is null || !cashAccount.IsPostingAccount || !cashAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "CustomerAdvance.InvalidCashAccount", $"Cash account must be an active posting account (was {(cashAccount is null ? "not found" : cashAccount.Code)})."));

        var advanceAccount = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.AdvanceAccountId, cancellationToken);

        if (advanceAccount is null || !advanceAccount.IsPostingAccount || !advanceAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "CustomerAdvance.InvalidAdvanceAccount", $"Advance account must be an active posting account (was {(advanceAccount is null ? "not found" : advanceAccount.Code)})."));

        if (request.AdvanceAccountId == request.CashAccountId)
            return Result.Failure<Guid>(Error.Validation("CustomerAdvance.SameAccount", "The advance account must be different from the cash account."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<Guid>(Error.Validation("CustomerAdvance.NoBaseCurrency", "No base currency is configured yet."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "CustomerAdvance.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.PaymentDate,
            request.Description ?? $"Advance received from {customer.Name}",
            sourceType: "CustomerAdvance",
            sourceId: null);

        CustomerPayment payment;

        try
        {
            journalEntry.AddLine(JournalEntryLine.Create(request.CashAccountId, request.Amount, 0m, baseCurrency.Code, 1m, request.Amount, 0m));
            journalEntry.AddLine(JournalEntryLine.Create(request.AdvanceAccountId, 0m, request.Amount, baseCurrency.Code, 1m, 0m, request.Amount));

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            payment = CustomerPayment.Create(
                id => $"RCPT-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.CustomerId, request.FiscalPeriodId, request.PaymentDate,
                request.CashAccountId, journalEntry.Id, request.Description, unappliedAmount: request.Amount, advanceAccountId: request.AdvanceAccountId);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("CustomerAdvance.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("CustomerAdvance.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        await unitOfWork.Repository<CustomerPayment>().AddAsync(payment, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(payment.Id);
    }
}
