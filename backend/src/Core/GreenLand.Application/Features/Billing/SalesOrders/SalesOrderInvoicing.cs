using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Application.Features.Billing.Rounding;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesOrders;

/// <summary>
/// "Invoice from Delivery" (spec §16): bills exactly what one Delivery Note shipped, as a Draft Sales Invoice
/// that is then posted like any other. Each invoice line is the order line carried over for the shipped
/// quantity -- price, discount choice, tax and revenue account as agreed -- and priced by the same Discount
/// Engine; if today's rules would charge a different amount than the order agreed for that share, it stops
/// and names the lines unless <paramref name="AcceptPricingChanges"/> says someone reviewed the new figures.
/// </summary>
public sealed record CreateInvoiceFromDeliveryCommand(
    Guid DeliveryNoteId,
    Guid FiscalPeriodId,
    DateOnly InvoiceDate,
    bool AcceptPricingChanges = false) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-invoices:write";
}

public sealed class CreateInvoiceFromDeliveryCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateInvoiceFromDeliveryCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateInvoiceFromDeliveryCommand request, CancellationToken cancellationToken)
    {
        var note = await dbContext.DeliveryNotes.Include(n => n.Lines).FirstOrDefaultAsync(n => n.Id == request.DeliveryNoteId, cancellationToken);

        if (note is null)
            return Result.Failure<Guid>(Error.NotFound("DeliveryNote.NotFound", $"Delivery note '{request.DeliveryNoteId}' was not found."));

        if (note.Status != DeliveryNoteStatus.Delivered)
            return Result.Failure<Guid>(Error.Validation("DeliveryNote.AlreadyInvoiced", $"Delivery note {note.Number} has already been invoiced."));

        var order = await dbContext.SalesOrders.Include(o => o.Lines).FirstAsync(o => o.Id == note.SalesOrderId, cancellationToken);
        var orderLines = order.Lines.ToDictionary(l => l.Id);

        var carried = note.Lines.OrderBy(l => l.LineNumber).Select(l => (orderLines[l.SalesOrderLineId], l.Quantity)).ToList();

        var invoice = await SalesOrderInvoicing.RaiseAsync(
            unitOfWork, dbContext, order, note, carried, request.FiscalPeriodId, request.InvoiceDate, request.AcceptPricingChanges,
            $"Delivery {note.Number} of sales order {order.Number}", cancellationToken);

        if (invoice.IsFailure)
            return invoice;

        try
        {
            note.MarkInvoiced(invoice.Value);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("DeliveryNote.InvalidTransition", ex.Message));
        }

        unitOfWork.Repository<DeliveryNote>().Update(note);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return invoice;
    }
}

/// <summary>
/// "Direct Invoice" (spec §16): bills a confirmed order's services straight from the order -- there is nothing
/// to ship -- for whatever of each service line is not yet invoiced. Goods are billed from their delivery
/// notes instead, so an invoice can never charge for something that has not left the warehouse.
/// </summary>
public sealed record CreateDirectInvoiceFromSalesOrderCommand(
    Guid SalesOrderId,
    Guid FiscalPeriodId,
    DateOnly InvoiceDate,
    bool AcceptPricingChanges = false) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-invoices:write";
}

public sealed class CreateDirectInvoiceFromSalesOrderCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateDirectInvoiceFromSalesOrderCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateDirectInvoiceFromSalesOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await dbContext.SalesOrders.Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == request.SalesOrderId, cancellationToken);

        if (order is null)
            return Result.Failure<Guid>(Error.NotFound("SalesOrder.NotFound", $"Sales order '{request.SalesOrderId}' was not found."));

        var carried = order.Lines
            .Where(l => !l.RequiresDelivery && l.InvoiceableQuantity > 0)
            .OrderBy(l => l.LineNumber)
            .Select(l => (l, l.InvoiceableQuantity))
            .ToList();

        if (carried.Count == 0)
        {
            return Result.Failure<Guid>(Error.Validation(
                "SalesOrder.NothingToInvoiceDirectly",
                "The order has no service left to invoice. Goods are invoiced from their delivery notes."));
        }

        var invoice = await SalesOrderInvoicing.RaiseAsync(
            unitOfWork, dbContext, order, null, carried, request.FiscalPeriodId, request.InvoiceDate, request.AcceptPricingChanges,
            $"Sales order {order.Number}", cancellationToken);

        if (invoice.IsFailure)
            return invoice;

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return invoice;
    }
}

internal static class SalesOrderInvoicing
{
    /// <summary>Drafts the invoice for <paramref name="carried"/> order lines and records them invoiced on the
    /// order; the caller saves.</summary>
    public static async Task<Result<Guid>> RaiseAsync(
        IUnitOfWork unitOfWork,
        IApplicationDbContext dbContext,
        SalesOrder order,
        DeliveryNote? note,
        IReadOnlyList<(SalesOrderLine Line, decimal Quantity)> carried,
        Guid fiscalPeriodId,
        DateOnly invoiceDate,
        bool acceptPricingChanges,
        string description,
        CancellationToken cancellationToken)
    {
        if (order.Status is not (SalesOrderStatus.Confirmed or SalesOrderStatus.Reserved or SalesOrderStatus.PartiallyDelivered or SalesOrderStatus.Delivered))
            return Result.Failure<Guid>(Error.Validation("SalesOrder.NotInvoiceable", $"A sales order in {order.Status} status cannot be invoiced."));

        // A part carried over is rounded by the configured rules, the same as the pricing that produced the order's own lines.
        var rounding = await RoundingRulesLoader.LoadAsync(dbContext, cancellationToken);

        var command = new CreateSalesInvoiceCommand(
            order.CustomerId,
            fiscalPeriodId,
            invoiceDate,
            ReceivableAccountId: null,
            RevenueAccountId: null,
            TaxAccountId: null,
            description,
            carried.Select(c => SalesDocuments.CarryOver(c.Line, c.Line.RevenueAccountId, c.Quantity, rounding.Line)).ToList(),
            order.ContractId,
            order.DiscountRuleSetId,
            order.HeaderDiscountType,
            SalesDocuments.HeaderDiscountValueFor(order, carried.Select(c => ((PricedSalesLine)c.Line, c.Quantity)), rounding.Invoice),
            CurrencyCode: order.CurrencyCode,
            CompanyId: order.CompanyId);

        var drafted = await SalesInvoiceDrafting.DraftAsync(
            dbContext, command, new SalesInvoiceSource(order.Id, note?.Id, carried.Select(c => c.Line.Id).ToList()), cancellationToken);

        if (drafted.IsFailure)
            return Result.Failure<Guid>(drafted.FirstError);

        var invoice = drafted.Value.Invoice;

        if (!acceptPricingChanges
            && SalesDocuments.Divergence(
                "SalesInvoice",
                carried.Select(c => ((PricedSalesLine)c.Line, c.Quantity)).ToList(),
                invoice.Lines.OrderBy(l => l.LineNumber).ToList()) is { } changed)
        {
            return Result.Failure<Guid>(changed);
        }

        try
        {
            foreach (var (line, quantity) in carried)
                order.RecordInvoicing(line.Id, quantity);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("SalesOrder.InvalidTransition", ex.Message));
        }

        invoice.AssignSalesperson(order.SalespersonId);

        await SalesInvoiceDrafting.AddAsync(unitOfWork, dbContext, drafted.Value, cancellationToken);

        return Result.Success(invoice.Id);
    }

    /// <summary>
    /// Gives an invoice's quantities back to the order it billed -- and reopens its delivery note -- when the
    /// invoice is cancelled as a draft or voided after posting, so the same goods can be invoiced again
    /// correctly rather than being stranded as "invoiced" by an invoice that no longer counts.
    /// </summary>
    public static async Task HandBackAsync(IApplicationDbContext dbContext, SalesInvoice invoice, CancellationToken cancellationToken)
    {
        if (invoice.SalesOrderId is not { } orderId)
            return;

        var order = await dbContext.SalesOrders.Include(o => o.Lines).FirstAsync(o => o.Id == orderId, cancellationToken);

        foreach (var line in invoice.Lines.Where(l => l.SalesOrderLineId is not null))
            order.ReverseInvoicing(line.SalesOrderLineId!.Value, line.Quantity);

        if (invoice.DeliveryNoteId is { } noteId)
        {
            var note = await dbContext.DeliveryNotes.FirstAsync(n => n.Id == noteId, cancellationToken);
            note.ReopenForInvoicing();
        }
    }
}
