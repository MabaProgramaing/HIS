using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Numbering;
using GreenLand.Application.Features.Billing.PostingRules;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;

public sealed class CreateSalesInvoiceCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateSalesInvoiceCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateSalesInvoiceCommand request, CancellationToken cancellationToken)
    {
        var customer = await dbContext.Customers.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.CustomerId, cancellationToken);

        if (customer is null)
            return Result.Failure<Guid>(Error.Validation("SalesInvoice.InvalidCustomer", "The specified customer does not exist."));

        if (!customer.IsActive)
            return Result.Failure<Guid>(Error.Validation("SalesInvoice.InactiveCustomer", "The specified customer is deactivated."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null)
            return Result.Failure<Guid>(Error.Validation("SalesInvoice.InvalidFiscalPeriod", "The specified fiscal period does not exist."));

        var resolved = await PostingRuleResolver.ResolveAsync(
            dbContext, PostingRuleEvents.SalesInvoicePosted, request.ReceivableAccountId, request.RevenueAccountId, cancellationToken);

        if (resolved.MissingSide is not null)
            return Result.Failure<Guid>(PostingRuleResolver.NoAccountError(resolved.MissingSide, PostingRuleEvents.SalesInvoicePosted));

        var receivableAccountId = resolved.DebitAccountId!.Value;
        var revenueAccountId = resolved.CreditAccountId!.Value;

        var accountIds = new[] { receivableAccountId, revenueAccountId };

        var accounts = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .Select(a => new { a.Id, a.IsActive, a.IsPostingAccount, a.Code })
            .ToListAsync(cancellationToken);

        if (accounts.Count != accountIds.Distinct().Count())
            return Result.Failure<Guid>(Error.Validation("SalesInvoice.InvalidAccount", "One or more specified accounts do not exist."));

        var badAccount = accounts.FirstOrDefault(a => !a.IsPostingAccount || !a.IsActive);

        if (badAccount is not null)
            return Result.Failure<Guid>(Error.Validation(
                "SalesInvoice.InvalidAccount", $"Account '{badAccount.Code}' must be an active posting account."));

        var numbering = await DocumentNumberGenerator.GenerateNextAsync(
            dbContext, NumberingDocumentType.SalesInvoice, fiscalPeriod.FiscalYearId, cancellationToken);

        if (numbering.IsFailure)
            return Result.Failure<Guid>(numbering.FirstError);

        SalesInvoice invoice;

        try
        {
            invoice = SalesInvoice.Create(
                _ => numbering.Value.Number,
                request.CustomerId,
                request.FiscalPeriodId,
                request.InvoiceDate,
                receivableAccountId,
                revenueAccountId,
                request.Amount,
                request.Description);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("SalesInvoice.Invalid", ex.Message));
        }

        if (numbering.Value.IsNewSequence)
            dbContext.BillingNumberingSequences.Add(numbering.Value.Sequence);

        await unitOfWork.Repository<SalesInvoice>().AddAsync(invoice, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(invoice.Id);
    }
}
