using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Discounts;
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

        var isTaxed = request.Lines.Any(l => l.TaxCodeId is not null || l.TaxGroupId is not null);
        Guid? taxAccountId = null;

        if (isTaxed)
        {
            taxAccountId = await PostingRuleResolver.ResolveTaxAccountAsync(
                dbContext, PostingRuleEvents.SalesInvoicePosted, request.TaxAccountId, cancellationToken);

            if (taxAccountId is null)
                return Result.Failure<Guid>(PostingRuleResolver.NoAccountError("tax", PostingRuleEvents.SalesInvoicePosted));
        }

        var accountIds = new[] { receivableAccountId, revenueAccountId, taxAccountId }
            .Concat(request.Lines.Select(l => l.RevenueAccountId))
            .OfType<Guid>()
            .Distinct()
            .ToList();

        var accounts = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .Select(a => new { a.Id, a.IsActive, a.IsPostingAccount, a.Code })
            .ToListAsync(cancellationToken);

        if (accounts.Count != accountIds.Count)
            return Result.Failure<Guid>(Error.Validation("SalesInvoice.InvalidAccount", "One or more specified accounts do not exist."));

        var badAccount = accounts.FirstOrDefault(a => !a.IsPostingAccount || !a.IsActive);

        if (badAccount is not null)
            return Result.Failure<Guid>(Error.Validation(
                "SalesInvoice.InvalidAccount", $"Account '{badAccount.Code}' must be an active posting account."));

        var itemIds = request.Lines.Where(l => l.ItemId is not null).Select(l => l.ItemId!.Value).Distinct().ToList();

        var activeItemCount = await dbContext.Items.AsNoTracking()
            .CountAsync(i => itemIds.Contains(i.Id) && i.IsActive, cancellationToken);

        if (activeItemCount != itemIds.Count)
            return Result.Failure<Guid>(Error.Validation("SalesInvoice.InvalidItem", "Every item on the invoice must exist and be active."));

        if (request.ContractId is { } contractId
            && !await dbContext.Contracts.AsNoTracking().AnyAsync(c => c.Id == contractId && c.IsActive, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation("SalesInvoice.InvalidContract", "The specified contract does not exist or is deactivated."));
        }

        var pricing = await new InvoicePricingResolver(dbContext).ResolveAsync(
            new InvoiceHeaderSpec(
                DiscountDirection.Sales, request.InvoiceDate, request.CustomerId, null, request.ContractId,
                request.DiscountRuleSetId, request.DiscountType, request.DiscountValue),
            request.Lines.Select(l => new InvoiceLineSpec(
                l.ItemId, l.Description, l.Quantity, l.UnitPrice, l.RevenueAccountId, l.TaxCodeId, l.TaxGroupId,
                l.DiscountType, l.DiscountValue, l.DiscountRuleSetId)).ToList(),
            cancellationToken);

        if (pricing.IsFailure)
            return Result.Failure<Guid>(pricing.FirstError);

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
                taxAccountId,
                request.Description,
                request.ContractId);

            invoice.SetLines(pricing.Value.Lines, pricing.Value.Discounts);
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
