using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Currencies;
using GreenLand.Application.Features.Billing.Numbering;
using GreenLand.Application.Features.Billing.Tax;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesOrders;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record SalesReturnLineDto(Guid Id, int LineNumber, Guid DeliveryNoteLineId, Guid ItemId, string ItemCode, decimal Quantity, decimal UnitCost);

public sealed record SalesReturnDto(
    Guid Id, string Number, Guid DeliveryNoteId, string DeliveryNoteNumber, Guid SalesInvoiceId, string SalesInvoiceNumber,
    Guid CustomerId, string CustomerName, DateOnly ReturnDate, string? Reason, Guid? CustomerCreditNoteId, decimal CreditAmount,
    IReadOnlyList<SalesReturnLineDto> Lines);

// ---- Void a delivery -----------------------------------------------------------------------------

/// <summary>
/// Takes back a delivery that was never invoiced -- shipped by mistake or refused at the door. The goods go back to
/// Available stock at the cost they left at, which reverses the cost of goods sold their shipment posted, and the order
/// can deliver them again. Once invoiced, a delivery is returned against (<see cref="CreateSalesReturnCommand"/>).
/// </summary>
public sealed record VoidDeliveryNoteCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:delivery-notes:write";
}

public sealed class VoidDeliveryNoteCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IInventoryConcurrencyLock concurrencyLock)
    : IRequestHandler<VoidDeliveryNoteCommand, Result>
{
    public async Task<Result> Handle(VoidDeliveryNoteCommand request, CancellationToken cancellationToken)
    {
        var note = await dbContext.DeliveryNotes.Include(n => n.Lines).FirstOrDefaultAsync(n => n.Id == request.Id, cancellationToken);

        if (note is null)
            return Result.Failure(Error.NotFound("DeliveryNote.NotFound", $"Delivery note '{request.Id}' was not found."));

        var order = await dbContext.SalesOrders.Include(o => o.Lines).FirstAsync(o => o.Id == note.SalesOrderId, cancellationToken);

        try
        {
            note.Void();

            foreach (var line in note.Lines)
                order.ReverseDelivery(line.SalesOrderLineId, line.Quantity);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("DeliveryNote.CannotVoid", ex.Message));
        }

        unitOfWork.Repository<DeliveryNote>().Update(note);
        unitOfWork.Repository<SalesOrder>().Update(order);

        foreach (var line in note.Lines.OrderBy(l => l.ItemId))
        {
            var unitCost = await SalesStockReturn.DeliveredUnitCostAsync(dbContext, note, line.ItemId, cancellationToken);
            await SalesStockReturn.PutBackAsync(
                dbContext, unitOfWork, concurrencyLock, line.ItemId, note.WarehouseId, line.Quantity, unitCost, note.Number,
                InventoryReasonCodes.SalesDeliveryVoid, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ---- Sales return --------------------------------------------------------------------------------

public sealed record SalesReturnLineInput(Guid DeliveryNoteLineId, decimal Quantity);

/// <summary>
/// Records goods coming back from a customer after an invoiced delivery (spec §184-185): they go back on the shelf at the
/// cost they left at, and a credit note takes exactly the returned lines' revenue and tax off the invoice -- each line's
/// own tax transactions, not a share of the whole invoice's. The invoice must still have that much open; a settled one
/// needs its money handed back through a refund instead.
/// </summary>
public sealed record CreateSalesReturnCommand(
    Guid DeliveryNoteId, DateOnly ReturnDate, Guid FiscalPeriodId, IReadOnlyList<SalesReturnLineInput> Lines, string? Reason = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-returns:write";
}

public sealed class CreateSalesReturnCommandValidator : AbstractValidator<CreateSalesReturnCommand>
{
    public CreateSalesReturnCommandValidator()
    {
        RuleFor(x => x.DeliveryNoteId).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(1000);
        RuleFor(x => x.Lines).NotEmpty();
        RuleFor(x => x.Lines).Must(l => l.Select(x => x.DeliveryNoteLineId).Distinct().Count() == l.Count)
            .When(x => x.Lines is not null).WithMessage("A delivery line appears once per return.");
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.DeliveryNoteLineId).NotEmpty();
            line.RuleFor(l => l.Quantity).GreaterThan(0m);
        });
    }
}

public sealed class CreateSalesReturnCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IInventoryConcurrencyLock concurrencyLock, IDateTimeProvider clock)
    : IRequestHandler<CreateSalesReturnCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateSalesReturnCommand request, CancellationToken cancellationToken)
    {
        var note = await dbContext.DeliveryNotes.Include(n => n.Lines).FirstOrDefaultAsync(n => n.Id == request.DeliveryNoteId, cancellationToken);

        if (note is null)
            return Fail("SalesReturn.DeliveryNotFound", $"Delivery note '{request.DeliveryNoteId}' was not found.");

        if (note.Status != DeliveryNoteStatus.Invoiced || note.SalesInvoiceId is not { } invoiceId)
            return Fail("SalesReturn.NotInvoiced", $"Delivery note {note.Number} has not been invoiced -- void it instead of returning against it.");

        var invoice = await dbContext.SalesInvoices.Include(i => i.Lines).FirstAsync(i => i.Id == invoiceId, cancellationToken);

        if (invoice.Status is not (SalesInvoiceStatus.Posted or SalesInvoiceStatus.PartiallyPaid) || invoice.JournalEntryId is not { } invoiceEntryId)
            return Fail("SalesReturn.InvoiceNotOpen", $"Invoice {invoice.Number} is {invoice.Status}; only an open posted invoice can be credited for a return.");

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Fail("SalesReturn.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings.");

        var currency = await DocumentCurrencies.ForDocumentAsync(
            dbContext, invoice.CurrencyCode, invoice.ExchangeRate, invoice.ExchangeRateDate, invoice.ExchangeRateSource, invoice.InvoiceDate, cancellationToken);

        if (currency.IsFailure)
            return Result.Failure<Guid>(currency.FirstError);

        var money = currency.Value;
        var rounding = money.Rounding;

        // Each returned delivery line and the invoice line that billed it, with the returned share of that invoice line.
        var returned = new List<(DeliveryNoteLine Line, decimal Quantity, SalesInvoiceLine InvoiceLine, decimal Share)>();

        foreach (var input in request.Lines)
        {
            var line = note.Lines.FirstOrDefault(l => l.Id == input.DeliveryNoteLineId);

            if (line is null)
                return Fail("SalesReturn.InvalidLine", $"Line '{input.DeliveryNoteLineId}' does not belong to delivery note {note.Number}.");

            var invoiceLine = invoice.Lines.FirstOrDefault(l => l.SalesOrderLineId == line.SalesOrderLineId);

            if (invoiceLine is null || invoiceLine.Quantity <= 0)
                return Fail("SalesReturn.NotBilled", $"Delivery line {line.LineNumber} was not billed on invoice {invoice.Number}.");

            returned.Add((line, input.Quantity, invoiceLine, Math.Min(1m, input.Quantity / invoiceLine.Quantity)));
        }

        var net = returned.Sum(r => rounding.Line.Round(r.InvoiceLine.NetAmount * r.Share));
        var tax = returned.Sum(r => rounding.Tax.Round(r.InvoiceLine.TaxAmount * r.Share));
        var amount = net + tax;

        if (amount <= 0)
            return Fail("SalesReturn.NothingToCredit", "The returned lines carry no value to credit.");

        if (amount > invoice.Balance)
            return Fail("SalesReturn.ExceedsBalance",
                $"The return is worth {amount:N2} but invoice {invoice.Number} has only {invoice.Balance:N2} open -- refund the difference instead.");

        var numbering = await DocumentNumberGenerator.GenerateNextForDateAsync(dbContext, NumberingDocumentType.SalesReturn, request.ReturnDate, cancellationToken);

        if (numbering.IsFailure)
            return Result.Failure<Guid>(numbering.FirstError);

        var journalEntry = JournalEntry.Create(
            id => $"JE-{clock.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId, request.ReturnDate, $"Sales return {numbering.Value.Number} against invoice {invoice.Number}",
            sourceType: "SalesReturn", sourceId: invoice.Id);

        // The returned lines' own tax, each at its share: a return is not a discount on the whole invoice.
        var open = await TaxReversal.LoadOpenAsync(dbContext, invoiceEntryId, cancellationToken);
        var taxReversals = TaxReversal.Reverse(
            returned.SelectMany(r => open.Where(o => o.Original.SourceLineNumber == r.InvoiceLine.LineNumber).Select(o => new TaxReversalPortion(o, r.Share))),
            rounding.Tax, request.ReturnDate, request.FiscalPeriodId, journalEntry.Id, $"Sales return against {invoice.Number}");

        var baseShare = invoice.BaseShareOf(amount, money.RoundBase);
        var taxBase = -taxReversals.Sum(t => t.TaxAmount);
        var revenueByAccount = returned
            .GroupBy(r => r.InvoiceLine.RevenueAccountId)
            .Select(g => (g.Key, Weight: g.Sum(r => rounding.Line.Round(r.InvoiceLine.NetAmount * r.Share))))
            .Where(r => r.Weight != 0)
            .ToList();
        var revenueBase = money.Currency.IsBaseCurrency
            ? revenueByAccount.ToDictionary(r => r.Key, r => r.Weight)
            : TaxReversal.Split(baseShare - taxBase, revenueByAccount, money.BaseRounding).ToDictionary(p => p.Key, p => p.Amount);
        var taxByAccount = taxReversals.GroupBy(t => t.TaxAccountId).Select(g => (g.Key, Weight: -g.Sum(t => t.TaxAmount))).Where(t => t.Weight != 0).ToList();
        var taxForeign = money.Currency.IsBaseCurrency
            ? taxByAccount.ToDictionary(t => t.Key, t => t.Weight)
            : TaxReversal.Split(tax, taxByAccount, rounding.Tax).ToDictionary(p => p.Key, p => p.Amount);

        SalesReturn salesReturn;
        CustomerCreditNote creditNote;
        var discountAccountId = await SalesDiscountPosting.AccountAsync(dbContext, cancellationToken);

        try
        {
            var (code, rate) = (money.Currency.Code, money.Currency.Rate);
            var (revenue, discount, discountBase) = SalesDiscountPosting.GrossUp(
                revenueByAccount.Select(r => (r.Key, r.Weight, revenueBase[r.Key])).ToList(),
                SalesDiscountPosting.Ratios(returned.Select(r => r.InvoiceLine)), discountAccountId, rounding.Line, money.BaseRounding);

            foreach (var (accountId, revenueAmount, baseAmount) in revenue)
                journalEntry.AddLine(JournalEntryLine.Create(accountId, revenueAmount, 0m, code, rate, baseAmount, 0m, companyId: invoice.CompanyId, branchId: invoice.BranchId));

            if (discount != 0)
                journalEntry.AddLine(JournalEntryLine.Create(discountAccountId!.Value, 0m, discount, code, rate, 0m, discountBase, "Sales discount", companyId: invoice.CompanyId, branchId: invoice.BranchId));

            foreach (var (accountId, weight) in taxByAccount)
                journalEntry.AddLine(JournalEntryLine.Create(accountId, taxForeign[accountId], 0m, code, rate, weight, 0m, companyId: invoice.CompanyId, branchId: invoice.BranchId));

            var receivable = revenueByAccount.Sum(r => r.Weight) + taxForeign.Values.Sum();

            journalEntry.AddLine(JournalEntryLine.Create(invoice.ReceivableAccountId, 0m, receivable, code, rate, 0m, baseShare, companyId: invoice.CompanyId, branchId: invoice.BranchId));

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(clock.UtcNow);

            invoice.ApplyCreditNote(receivable, baseShare);

            creditNote = CustomerCreditNote.Create(
                id => $"CN-{clock.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                invoice.CustomerId, invoice.Id, request.FiscalPeriodId, request.ReturnDate, journalEntry.Id, receivable,
                $"Return {numbering.Value.Number}" + (request.Reason is null ? "" : $": {request.Reason.Trim()}"), taxForeign.Values.Sum(), baseShare);

            salesReturn = SalesReturn.Create(_ => numbering.Value.Number, note.Id, invoice.Id, invoice.CustomerId, note.WarehouseId, request.ReturnDate, request.Reason);

            foreach (var (line, quantity, _, _) in returned)
            {
                note.RecordReturn(line.Id, quantity);
                var unitCost = await SalesStockReturn.DeliveredUnitCostAsync(dbContext, note, line.ItemId, cancellationToken);
                salesReturn.AddLine(line.Id, line.ItemId, quantity, unitCost);
            }

            salesReturn.AttachCreditNote(creditNote.Id, receivable);
        }
        catch (InvalidOperationException ex)
        {
            return Fail("SalesReturn.Invalid", ex.Message);
        }
        catch (ArgumentException ex)
        {
            return Fail("SalesReturn.Invalid", ex.Message);
        }

        if (numbering.Value.IsNewSequence)
            dbContext.BillingNumberingSequences.Add(numbering.Value.Sequence);

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        await unitOfWork.Repository<CustomerCreditNote>().AddAsync(creditNote, cancellationToken);
        await unitOfWork.Repository<SalesReturn>().AddAsync(salesReturn, cancellationToken);

        foreach (var reversal in taxReversals)
            await unitOfWork.Repository<TaxTransaction>().AddAsync(reversal, cancellationToken);

        unitOfWork.Repository<SalesInvoice>().Update(invoice);
        unitOfWork.Repository<DeliveryNote>().Update(note);

        foreach (var line in salesReturn.Lines.OrderBy(l => l.ItemId))
        {
            await SalesStockReturn.PutBackAsync(
                dbContext, unitOfWork, concurrencyLock, line.ItemId, note.WarehouseId, line.Quantity, line.UnitCost, salesReturn.Number,
                InventoryReasonCodes.SalesReturn, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(salesReturn.Id);
    }

    private static Result<Guid> Fail(string code, string message) => Result.Failure<Guid>(Error.Validation(code, message));
}

// ---- List ------------------------------------------------------------------------------------------

public sealed record ListSalesReturnsQuery(Guid? DeliveryNoteId = null) : IQuery<Result<IReadOnlyList<SalesReturnDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-returns:read";
}

public sealed class ListSalesReturnsQueryHandler(IApplicationDbContext dbContext) : IRequestHandler<ListSalesReturnsQuery, Result<IReadOnlyList<SalesReturnDto>>>
{
    public async Task<Result<IReadOnlyList<SalesReturnDto>>> Handle(ListSalesReturnsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.SalesReturns.AsNoTracking().Include(r => r.Lines).AsQueryable();

        if (request.DeliveryNoteId is { } noteId)
            query = query.Where(r => r.DeliveryNoteId == noteId);

        var returns = await query.OrderByDescending(r => r.ReturnDate).ThenByDescending(r => r.Number).ToListAsync(cancellationToken);

        var noteIds = returns.Select(r => r.DeliveryNoteId).Distinct().ToList();
        var notes = await dbContext.DeliveryNotes.AsNoTracking().Where(n => noteIds.Contains(n.Id)).ToDictionaryAsync(n => n.Id, n => n.Number, cancellationToken);
        var invoiceIds = returns.Select(r => r.SalesInvoiceId).Distinct().ToList();
        var invoices = await dbContext.SalesInvoices.AsNoTracking().Where(i => invoiceIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Number, cancellationToken);
        var customerIds = returns.Select(r => r.CustomerId).Distinct().ToList();
        var customers = await dbContext.Customers.AsNoTracking().Where(c => customerIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);
        var itemIds = returns.SelectMany(r => r.Lines).Select(l => l.ItemId).Distinct().ToList();
        var items = await dbContext.Items.AsNoTracking().Where(i => itemIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Code, cancellationToken);

        return Result.Success<IReadOnlyList<SalesReturnDto>>(returns.Select(r => new SalesReturnDto(
            r.Id, r.Number, r.DeliveryNoteId, notes.GetValueOrDefault(r.DeliveryNoteId, "?"), r.SalesInvoiceId, invoices.GetValueOrDefault(r.SalesInvoiceId, "?"),
            r.CustomerId, customers.GetValueOrDefault(r.CustomerId, "?"), r.ReturnDate, r.Reason, r.CustomerCreditNoteId, r.CreditAmount,
            r.Lines.OrderBy(l => l.LineNumber).Select(l => new SalesReturnLineDto(
                l.Id, l.LineNumber, l.DeliveryNoteLineId, l.ItemId, items.GetValueOrDefault(l.ItemId, "?"), l.Quantity, l.UnitCost)).ToList())).ToList());
    }
}

// ---- Stock -------------------------------------------------------------------------------------------

/// <summary>Goods coming back from a customer: a <c>ReturnIn</c> into Available stock at the cost they left at, so the
/// inventory value and the cost-of-goods-sold posting both reverse what the delivery did.</summary>
internal static class SalesStockReturn
{
    /// <summary>What a delivery's goods of one item cost when they were issued, quantity-weighted; the item's current
    /// average when the issue carried no cost.</summary>
    public static async Task<decimal> DeliveredUnitCostAsync(IApplicationDbContext dbContext, DeliveryNote note, Guid itemId, CancellationToken cancellationToken)
    {
        var issues = await dbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.ReferenceNumber == note.Number && t.ItemId == itemId && t.WarehouseId == note.WarehouseId
                && t.Type == InventoryTransactionType.Issue && t.UnitCost != null)
            .Select(t => new { t.Quantity, UnitCost = t.UnitCost!.Value })
            .ToListAsync(cancellationToken);

        var quantity = issues.Sum(i => i.Quantity);

        if (quantity > 0)
            return Math.Round(issues.Sum(i => i.Quantity * i.UnitCost) / quantity, 4, MidpointRounding.AwayFromZero);

        return await InventoryCostProjector.GetAverageAsync(dbContext, itemId, note.WarehouseId, cancellationToken) ?? 0m;
    }

    public static async Task PutBackAsync(
        IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IInventoryConcurrencyLock concurrencyLock,
        Guid itemId, Guid warehouseId, decimal quantity, decimal unitCost, string reference, string reasonCode, CancellationToken cancellationToken)
    {
        await concurrencyLock.AcquireAsync(itemId, warehouseId, cancellationToken);

        var transaction = InventoryTransaction.Create(
            InventoryTransactionType.ReturnIn, itemId, warehouseId, quantity,
            referenceNumber: reference, reasonCode: reasonCode, stockStatus: StockStatus.Available);

        await unitOfWork.Repository<InventoryTransaction>().AddAsync(transaction, cancellationToken);
        await StockBalanceProjector.ApplyAsync(dbContext, transaction, cancellationToken);

        var currency = await dbContext.ItemCostStates.AsNoTracking()
            .Where(s => s.ItemId == itemId && s.WarehouseId == warehouseId)
            .Select(s => s.CurrencyCode)
            .FirstOrDefaultAsync(cancellationToken)
            ?? await dbContext.Currencies.AsNoTracking().Where(c => c.IsBaseCurrency).Select(c => c.Code).FirstOrDefaultAsync(cancellationToken)
            ?? "USD";

        await InventoryCostProjector.AbsorbAsync(dbContext, transaction, unitCost, currency, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
