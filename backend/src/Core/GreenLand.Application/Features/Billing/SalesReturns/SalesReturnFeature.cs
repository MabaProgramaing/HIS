using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Rounding;
using GreenLand.Application.Features.Billing.SalesOrders;
using GreenLand.Application.Features.Billing.Tax;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesReturns;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record SalesReturnLineDto(
    Guid Id, int LineNumber, Guid SalesInvoiceLineId, Guid? ItemId, decimal Quantity, decimal NetAmount, decimal TaxAmount, bool Restocked);

public sealed record SalesReturnDto(
    Guid Id,
    string Number,
    Guid SalesInvoiceId,
    string SalesInvoiceNumber,
    Guid CustomerId,
    DateOnly ReturnDate,
    string? Notes,
    Guid? DeliveryNoteId,
    Guid? WarehouseId,
    decimal NetAmount,
    decimal TaxAmount,
    decimal Amount,
    Guid JournalEntryId,
    IReadOnlyList<SalesReturnLineDto> Lines);

/// <summary>What is still returnable on each line of a posted invoice.</summary>
public sealed record ReturnableInvoiceLineDto(
    Guid SalesInvoiceLineId, int LineNumber, Guid? ItemId, string? Description, decimal Quantity, decimal ReturnedQuantity, decimal ReturnableQuantity);

// ---- Create ----------------------------------------------------------------------------------

public sealed record SalesReturnLineInput(Guid SalesInvoiceLineId, decimal Quantity);

/// <summary>
/// Takes goods back against a posted invoice (spec §184, §186), partially at line and quantity level. Reverses
/// the returned share of revenue and output tax against the receivable in one journal entry, and -- for goods
/// that were delivered -- puts them back into the delivering warehouse at the cost they shipped at, so the
/// inventory bridge reverses their cost of sale.
/// </summary>
public sealed record CreateSalesReturnCommand(
    Guid SalesInvoiceId,
    Guid FiscalPeriodId,
    DateOnly ReturnDate,
    IReadOnlyList<SalesReturnLineInput> Lines,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-returns:write";
}

public sealed class CreateSalesReturnCommandValidator : AbstractValidator<CreateSalesReturnCommand>
{
    public CreateSalesReturnCommandValidator()
    {
        RuleFor(x => x.SalesInvoiceId).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.Notes).MaximumLength(1000);
        RuleFor(x => x.Lines).NotEmpty().WithMessage("A return names at least one line.");
        RuleFor(x => x.Lines).Must(l => l.Select(x => x.SalesInvoiceLineId).Distinct().Count() == l.Count)
            .WithMessage("An invoice line appears once per return.");
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.SalesInvoiceLineId).NotEmpty();
            line.RuleFor(l => l.Quantity).GreaterThan(0m);
        });
    }
}

public sealed class CreateSalesReturnCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IInventoryConcurrencyLock concurrencyLock,
    IDocumentNumberGenerator documentNumberGenerator,
    ICurrentUserService currentUser,
    IDateTimeProvider clock)
    : IRequestHandler<CreateSalesReturnCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateSalesReturnCommand request, CancellationToken cancellationToken)
    {
        var invoice = await dbContext.SalesInvoices.Include(i => i.Lines).FirstOrDefaultAsync(i => i.Id == request.SalesInvoiceId, cancellationToken);

        if (invoice is null)
            return Result.Failure<Guid>(Error.NotFound("SalesReturn.InvoiceNotFound", $"Sales invoice '{request.SalesInvoiceId}' was not found."));

        if (invoice.JournalEntryId is not { } invoiceEntryId)
            return Result.Failure<Guid>(Error.Validation("SalesReturn.InvoiceNotPosted", $"Invoice {invoice.Number} has not been posted."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<Guid>(Error.Validation("SalesReturn.NoBaseCurrency", "No base currency is configured yet."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
        {
            return Result.Failure<Guid>(Error.Validation(
                "SalesReturn.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));
        }

        var delivery = invoice.DeliveryNoteId is { } deliveryId
            ? await dbContext.DeliveryNotes.AsNoTracking().FirstOrDefaultAsync(n => n.Id == deliveryId, cancellationToken)
            : null;

        var history = await SalesReturnHistory.ByInvoiceLineAsync(dbContext, invoice.Id, cancellationToken);
        var rounding = await RoundingRulesLoader.LoadAsync(dbContext, cancellationToken);
        var openTax = await TaxReversal.LoadOpenAsync(dbContext, invoiceEntryId, cancellationToken);

        SalesReturn salesReturn;
        JournalEntry journalEntry;
        var taxReversals = new List<TaxTransaction>();

        try
        {
            salesReturn = SalesReturn.Create(
                id => $"SR-{clock.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                invoice, request.FiscalPeriodId, request.ReturnDate, delivery?.WarehouseId, request.Notes);

            journalEntry = JournalEntry.Create(
                id => $"JE-{clock.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.FiscalPeriodId,
                request.ReturnDate,
                $"Sales return {salesReturn.Number} against invoice {invoice.Number}",
                sourceType: "SalesReturn",
                sourceId: salesReturn.Id);

            foreach (var input in request.Lines)
            {
                var invoiceLine = invoice.Lines.FirstOrDefault(l => l.Id == input.SalesInvoiceLineId)
                    ?? throw new InvalidOperationException($"Line '{input.SalesInvoiceLineId}' does not belong to invoice {invoice.Number}.");

                var returned = history.GetValueOrDefault(invoiceLine.Id, SalesReturnLineHistory.None);
                var share = input.Quantity >= invoiceLine.Quantity - returned.Quantity ? 1m : input.Quantity / invoiceLine.Quantity;

                var lineReversals = TaxReversal.Reverse(
                    openTax.Where(t => t.Original.SourceLineNumber == invoiceLine.LineNumber).Select(t => new TaxReversalPortion(t, share)),
                    rounding.Tax, request.ReturnDate, request.FiscalPeriodId, journalEntry.Id,
                    $"Return against {invoice.Number} line {invoiceLine.LineNumber}");

                taxReversals.AddRange(lineReversals);
                salesReturn.AddLine(invoiceLine, input.Quantity, returned, -lineReversals.Sum(t => t.TaxAmount), rounding.Line);
            }

            if (salesReturn.Amount > invoice.Balance)
            {
                return Result.Failure<Guid>(Error.Validation(
                    "SalesReturn.ExceedsBalance",
                    $"The return is worth {salesReturn.Amount:0.##} but invoice {invoice.Number} has only {invoice.Balance:0.##} outstanding -- "
                    + "refund or un-allocate the customer's payment first."));
            }

            var currency = baseCurrency.Code;

            foreach (var revenue in salesReturn.Lines.GroupBy(l => l.RevenueAccountId))
            {
                var net = revenue.Sum(l => l.NetAmount);

                if (net != 0)
                    journalEntry.AddLine(JournalEntryLine.Create(revenue.Key, net, 0m, currency, 1m, net, 0m));
            }

            foreach (var taxAccount in taxReversals.GroupBy(t => t.TaxAccountId))
            {
                var tax = -taxAccount.Sum(t => t.TaxAmount);

                if (tax != 0)
                    journalEntry.AddLine(JournalEntryLine.Create(taxAccount.Key, tax, 0m, currency, 1m, tax, 0m));
            }

            journalEntry.AddLine(JournalEntryLine.Create(invoice.ReceivableAccountId, 0m, salesReturn.Amount, currency, 1m, 0m, salesReturn.Amount));

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(clock.UtcNow);

            // A return is a non-cash reduction of what the customer owes, exactly like a credit note.
            invoice.ApplyCreditNote(salesReturn.Amount);
            salesReturn.MarkPosted(journalEntry.Id);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("SalesReturn.Invalid", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("SalesReturn.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        await unitOfWork.Repository<SalesReturn>().AddAsync(salesReturn, cancellationToken);

        foreach (var reversal in taxReversals)
            await unitOfWork.Repository<TaxTransaction>().AddAsync(reversal, cancellationToken);

        unitOfWork.Repository<SalesInvoice>().Update(invoice);

        if (delivery is not null)
        {
            var stock = new SalesOrderStock(dbContext, unitOfWork, concurrencyLock, documentNumberGenerator, currentUser, clock);

            foreach (var line in salesReturn.Lines.Where(l => l.Restocked).OrderBy(l => l.ItemId))
            {
                var restocked = await stock.ReturnToStockAsync(
                    line.ItemId!.Value, delivery.WarehouseId, delivery.Number, line.Quantity, InventoryReasonCodes.SalesReturn, baseCurrency.Code, cancellationToken);

                if (restocked.IsFailure)
                    return Result.Failure<Guid>(restocked.FirstError);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(salesReturn.Id);
    }
}

internal static class SalesReturnHistory
{
    public static async Task<Dictionary<Guid, SalesReturnLineHistory>> ByInvoiceLineAsync(
        IApplicationDbContext dbContext, Guid salesInvoiceId, CancellationToken cancellationToken)
    {
        var lines = await dbContext.SalesReturns.AsNoTracking()
            .Where(r => r.SalesInvoiceId == salesInvoiceId)
            .SelectMany(r => r.Lines)
            .Select(l => new { l.SalesInvoiceLineId, l.Quantity, l.NetAmount })
            .ToListAsync(cancellationToken);

        return lines
            .GroupBy(l => l.SalesInvoiceLineId)
            .ToDictionary(g => g.Key, g => new SalesReturnLineHistory(g.Sum(l => l.Quantity), g.Sum(l => l.NetAmount)));
    }
}

// ---- Queries ---------------------------------------------------------------------------------

public sealed record ListSalesReturnsQuery(Guid? SalesInvoiceId = null) : IQuery<Result<IReadOnlyList<SalesReturnDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-returns:read";
}

public sealed class ListSalesReturnsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSalesReturnsQuery, Result<IReadOnlyList<SalesReturnDto>>>
{
    public async Task<Result<IReadOnlyList<SalesReturnDto>>> Handle(ListSalesReturnsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.SalesReturns.AsNoTracking().Include(r => r.Lines).AsQueryable();

        if (request.SalesInvoiceId is { } invoiceId)
            query = query.Where(r => r.SalesInvoiceId == invoiceId);

        var returns = await query.OrderByDescending(r => r.ReturnDate).ThenByDescending(r => r.Number).ToListAsync(cancellationToken);

        var invoiceIds = returns.Select(r => r.SalesInvoiceId).Distinct().ToList();
        var invoiceNumbers = await dbContext.SalesInvoices.AsNoTracking()
            .Where(i => invoiceIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Number, cancellationToken);

        var dtos = returns.Select(r => new SalesReturnDto(
                r.Id, r.Number, r.SalesInvoiceId, invoiceNumbers.GetValueOrDefault(r.SalesInvoiceId, string.Empty), r.CustomerId, r.ReturnDate,
                r.Notes, r.DeliveryNoteId, r.WarehouseId, r.NetAmount, r.TaxAmount, r.Amount, r.JournalEntryId,
                r.Lines.OrderBy(l => l.LineNumber).Select(l => new SalesReturnLineDto(
                    l.Id, l.LineNumber, l.SalesInvoiceLineId, l.ItemId, l.Quantity, l.NetAmount, l.TaxAmount, l.Restocked)).ToList()))
            .ToList();

        return Result.Success<IReadOnlyList<SalesReturnDto>>(dtos);
    }
}

public sealed record GetReturnableInvoiceLinesQuery(Guid SalesInvoiceId) : IQuery<Result<IReadOnlyList<ReturnableInvoiceLineDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-returns:read";
}

public sealed class GetReturnableInvoiceLinesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetReturnableInvoiceLinesQuery, Result<IReadOnlyList<ReturnableInvoiceLineDto>>>
{
    public async Task<Result<IReadOnlyList<ReturnableInvoiceLineDto>>> Handle(GetReturnableInvoiceLinesQuery request, CancellationToken cancellationToken)
    {
        var invoice = await dbContext.SalesInvoices.AsNoTracking().Include(i => i.Lines).FirstOrDefaultAsync(i => i.Id == request.SalesInvoiceId, cancellationToken);

        if (invoice is null)
            return Result.Failure<IReadOnlyList<ReturnableInvoiceLineDto>>(Error.NotFound("SalesReturn.InvoiceNotFound", $"Sales invoice '{request.SalesInvoiceId}' was not found."));

        var history = await SalesReturnHistory.ByInvoiceLineAsync(dbContext, invoice.Id, cancellationToken);

        var dtos = invoice.Lines.OrderBy(l => l.LineNumber).Select(l =>
            {
                var returned = history.GetValueOrDefault(l.Id, SalesReturnLineHistory.None).Quantity;
                return new ReturnableInvoiceLineDto(l.Id, l.LineNumber, l.ItemId, l.Description, l.Quantity, returned, l.Quantity - returned);
            })
            .ToList();

        return Result.Success<IReadOnlyList<ReturnableInvoiceLineDto>>(dtos);
    }
}
