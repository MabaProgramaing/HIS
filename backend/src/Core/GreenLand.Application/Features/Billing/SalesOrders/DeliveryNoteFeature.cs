using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Numbering;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesOrders;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record DeliveryNoteLineDto(
    Guid Id, int LineNumber, Guid SalesOrderLineId, Guid ItemId, string ItemCode, string ItemName, decimal OrderedQuantity, decimal Quantity);

public sealed record DeliveryNoteDto(
    Guid Id,
    string Number,
    Guid SalesOrderId,
    string SalesOrderNumber,
    Guid CustomerId,
    string CustomerCode,
    string CustomerName,
    Guid WarehouseId,
    string WarehouseName,
    DateOnly DeliveryDate,
    string? Notes,
    DeliveryNoteStatus Status,
    Guid? SalesInvoiceId,
    string? SalesInvoiceNumber,
    IReadOnlyList<DeliveryNoteLineDto> Lines);

// ---- Create --------------------------------------------------------------------------------------

public sealed record DeliveryNoteLineInput(Guid SalesOrderLineId, decimal Quantity);

/// <summary>
/// Records a shipment against a confirmed order and takes the goods off the shelf in the same transaction
/// (spec §16 "Partial Deliveries" / "Full Deliveries"). With no <paramref name="Lines"/> it ships everything
/// still open on the order -- a full delivery; with lines, just those quantities.
/// </summary>
public sealed record CreateDeliveryNoteCommand(
    Guid SalesOrderId,
    DateOnly DeliveryDate,
    string? Notes = null,
    IReadOnlyList<DeliveryNoteLineInput>? Lines = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:delivery-notes:write";
}

public sealed class CreateDeliveryNoteCommandValidator : AbstractValidator<CreateDeliveryNoteCommand>
{
    public CreateDeliveryNoteCommandValidator()
    {
        RuleFor(x => x.SalesOrderId).NotEmpty();
        RuleFor(x => x.Notes).MaximumLength(1000);
        RuleFor(x => x.Lines!).NotEmpty().When(x => x.Lines is not null).WithMessage("A partial delivery names at least one line.");
        RuleFor(x => x.Lines!).Must(l => l.Select(x => x.SalesOrderLineId).Distinct().Count() == l.Count)
            .When(x => x.Lines is not null).WithMessage("An order line appears once per delivery.");
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.SalesOrderLineId).NotEmpty();
            line.RuleFor(l => l.Quantity).GreaterThan(0m);
        }).When(x => x.Lines is not null);
    }
}

public sealed class CreateDeliveryNoteCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IInventoryConcurrencyLock concurrencyLock,
    IDocumentNumberGenerator documentNumberGenerator,
    ICurrentUserService currentUser,
    IDateTimeProvider clock)
    : IRequestHandler<CreateDeliveryNoteCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateDeliveryNoteCommand request, CancellationToken cancellationToken)
    {
        var order = await dbContext.SalesOrders.Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == request.SalesOrderId, cancellationToken);

        if (order is null)
            return Result.Failure<Guid>(Error.NotFound("SalesOrder.NotFound", $"Sales order '{request.SalesOrderId}' was not found."));

        var shipments = request.Lines?.Select(l => (l.SalesOrderLineId, l.Quantity)).ToList()
            ?? order.Lines.Where(l => l.OpenToDeliver > 0).OrderBy(l => l.LineNumber).Select(l => (l.Id, l.OpenToDeliver)).ToList();

        if (shipments.Count == 0)
            return Result.Failure<Guid>(Error.Validation("DeliveryNote.NothingToDeliver", $"Sales order {order.Number} has no goods left to deliver."));

        if (order.WarehouseId is not { } warehouseId)
            return Result.Failure<Guid>(Error.Validation("DeliveryNote.NoWarehouse", "The order has no warehouse to ship from."));

        var numbering = await DocumentNumberGenerator.GenerateNextForDateAsync(
            dbContext, NumberingDocumentType.DeliveryNote, request.DeliveryDate, cancellationToken);

        if (numbering.IsFailure)
            return Result.Failure<Guid>(numbering.FirstError);

        DeliveryNote note;
        var issues = new List<(SalesOrderLine Line, decimal Quantity, decimal FromReserved)>();

        try
        {
            note = DeliveryNote.Create(_ => numbering.Value.Number, order.Id, order.CustomerId, warehouseId, request.DeliveryDate, request.Notes);

            foreach (var (lineId, quantity) in shipments)
            {
                var line = order.Lines.FirstOrDefault(l => l.Id == lineId)
                    ?? throw new InvalidOperationException($"Line '{lineId}' does not belong to sales order {order.Number}.");

                var fromReserved = order.RecordDelivery(line.Id, quantity);
                note.AddLine(line.Id, line.ItemId!.Value, line.Quantity, quantity);
                issues.Add((line, quantity, fromReserved));
            }
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("DeliveryNote.Invalid", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("DeliveryNote.Invalid", ex.Message));
        }

        if (numbering.Value.IsNewSequence)
            dbContext.BillingNumberingSequences.Add(numbering.Value.Sequence);

        await unitOfWork.Repository<DeliveryNote>().AddAsync(note, cancellationToken);
        unitOfWork.Repository<SalesOrder>().Update(order);

        var stock = new SalesOrderStock(dbContext, unitOfWork, concurrencyLock, documentNumberGenerator, currentUser, clock);

        foreach (var (line, quantity, fromReserved) in issues.OrderBy(i => i.Line.ItemId))
        {
            var issued = await stock.IssueAsync(order, line, quantity, fromReserved, note.Number, cancellationToken);

            if (issued.IsFailure)
                return Result.Failure<Guid>(issued.FirstError);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(note.Id);
    }
}

// ---- Void ----------------------------------------------------------------------------------------

/// <summary>
/// Undoes a delivery that should not have been recorded -- wrong quantities, goods that never left (spec §16).
/// Only a delivery not yet invoiced can be voided: once billed, the goods come back through a sales return
/// instead, which also reverses the revenue. The stock goes back where it came from at the cost it shipped at
/// (reversing the cost of sale), the order's delivered quantities fall back, and whatever is open again is
/// re-reserved from Available stock, so the order is where it stood before the delivery.
/// </summary>
public sealed record VoidDeliveryNoteCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:delivery-notes:write";
}

public sealed class VoidDeliveryNoteCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IInventoryConcurrencyLock concurrencyLock,
    IDocumentNumberGenerator documentNumberGenerator,
    ICurrentUserService currentUser,
    IDateTimeProvider clock)
    : IRequestHandler<VoidDeliveryNoteCommand, Result>
{
    public async Task<Result> Handle(VoidDeliveryNoteCommand request, CancellationToken cancellationToken)
    {
        var note = await dbContext.DeliveryNotes.Include(n => n.Lines).FirstOrDefaultAsync(n => n.Id == request.Id, cancellationToken);

        if (note is null)
            return Result.Failure(Error.NotFound("DeliveryNote.NotFound", $"Delivery note '{request.Id}' was not found."));

        var order = await dbContext.SalesOrders.Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == note.SalesOrderId, cancellationToken);

        if (order is null)
            return Result.Failure(Error.Validation("DeliveryNote.OrderMissing", "The delivery's sales order could not be found."));

        var currency = await dbContext.Currencies.AsNoTracking().Where(c => c.IsBaseCurrency).Select(c => c.Code).FirstOrDefaultAsync(cancellationToken);

        if (currency is null)
            return Result.Failure(Error.Validation("DeliveryNote.NoBaseCurrency", "No base currency is configured yet."));

        try
        {
            note.Void(clock.UtcNow);

            foreach (var line in note.Lines)
                order.ReverseDelivery(line.SalesOrderLineId, line.Quantity);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("DeliveryNote.CannotVoid", ex.Message));
        }

        unitOfWork.Repository<DeliveryNote>().Update(note);
        unitOfWork.Repository<SalesOrder>().Update(order);

        var stock = new SalesOrderStock(dbContext, unitOfWork, concurrencyLock, documentNumberGenerator, currentUser, clock);

        foreach (var line in note.Lines.OrderBy(l => l.ItemId))
        {
            var returned = await stock.ReturnToStockAsync(
                line.ItemId, note.WarehouseId, note.Number, line.Quantity, InventoryReasonCodes.SalesDeliveryVoid, currency, cancellationToken);

            if (returned.IsFailure)
                return returned;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        await stock.ReserveOpenQuantitiesAsync(order, cancellationToken);

        return Result.Success();
    }
}

// ---- Queries -------------------------------------------------------------------------------------

public sealed record ListDeliveryNotesQuery(Guid? SalesOrderId = null) : IQuery<Result<IReadOnlyList<DeliveryNoteDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:delivery-notes:read";
}

public sealed class ListDeliveryNotesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListDeliveryNotesQuery, Result<IReadOnlyList<DeliveryNoteDto>>>
{
    public async Task<Result<IReadOnlyList<DeliveryNoteDto>>> Handle(ListDeliveryNotesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.DeliveryNotes.AsNoTracking().Include(n => n.Lines).AsQueryable();

        if (request.SalesOrderId is { } orderId)
            query = query.Where(n => n.SalesOrderId == orderId);

        var notes = await query.OrderByDescending(n => n.DeliveryDate).ThenByDescending(n => n.Number).ToListAsync(cancellationToken);

        var orderIds = notes.Select(n => n.SalesOrderId).Distinct().ToList();
        var orderNumbers = await dbContext.SalesOrders.AsNoTracking()
            .Where(o => orderIds.Contains(o.Id)).ToDictionaryAsync(o => o.Id, o => o.Number, cancellationToken);

        var customerIds = notes.Select(n => n.CustomerId).Distinct().ToList();
        var customers = await dbContext.Customers.AsNoTracking()
            .Where(c => customerIds.Contains(c.Id)).Select(c => new { c.Id, c.Code, c.Name }).ToDictionaryAsync(c => c.Id, cancellationToken);

        var warehouseIds = notes.Select(n => n.WarehouseId).Distinct().ToList();
        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id)).ToDictionaryAsync(w => w.Id, w => w.Name, cancellationToken);

        var invoiceIds = notes.Select(n => n.SalesInvoiceId).OfType<Guid>().Distinct().ToList();
        var invoiceNumbers = await dbContext.SalesInvoices.AsNoTracking()
            .Where(i => invoiceIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Number, cancellationToken);

        var itemIds = notes.SelectMany(n => n.Lines).Select(l => l.ItemId).Distinct().ToList();
        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id)).Select(i => new { i.Id, i.Code, i.Name }).ToDictionaryAsync(i => i.Id, cancellationToken);

        var dtos = notes.Select(n => new DeliveryNoteDto(
            n.Id, n.Number, n.SalesOrderId, orderNumbers[n.SalesOrderId], n.CustomerId, customers[n.CustomerId].Code, customers[n.CustomerId].Name,
            n.WarehouseId, warehouses[n.WarehouseId], n.DeliveryDate, n.Notes, n.Status, n.SalesInvoiceId,
            n.SalesInvoiceId is { } invoiceId ? invoiceNumbers.GetValueOrDefault(invoiceId) : null,
            n.Lines.OrderBy(l => l.LineNumber).Select(l => new DeliveryNoteLineDto(
                l.Id, l.LineNumber, l.SalesOrderLineId, l.ItemId, items[l.ItemId].Code, items[l.ItemId].Name, l.OrderedQuantity, l.Quantity)).ToList()))
            .ToList();

        return Result.Success<IReadOnlyList<DeliveryNoteDto>>(dtos);
    }
}
