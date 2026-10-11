using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Credit;
using GreenLand.Application.Features.Billing.Numbering;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Application.Features.Billing.Rounding;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesOrders;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record SalesOrderDto(
    Guid Id,
    string Number,
    Guid CustomerId,
    string CustomerCode,
    string CustomerName,
    DateOnly OrderDate,
    Guid? WarehouseId,
    string? WarehouseName,
    DateOnly? RequestedDeliveryDate,
    Guid? SourceQuotationId,
    string? Description,
    Guid? ContractId,
    Guid? SalespersonId,
    Guid? DiscountRuleSetId,
    InvoiceDiscountType? HeaderDiscountType,
    decimal HeaderDiscountValue,
    decimal Subtotal,
    decimal DiscountTotal,
    decimal TaxTotal,
    decimal Total,
    SalesOrderStatus Status,
    DateTimeOffset? ConfirmedAt,
    DateTimeOffset? CancelledAt,
    IReadOnlyList<SalesDocumentLineDto> Lines,
    Guid? CompanyId = null,
    string? CurrencyCode = null,
    decimal ExchangeRate = 1m);

/// <summary>The four stock figures spec §126 asks a seller to tell apart, for one item in one warehouse.</summary>
/// <param name="Incoming">Still owed by suppliers on approved purchase orders into this warehouse.</param>
public sealed record SalesItemAvailabilityDto(Guid ItemId, Guid WarehouseId, decimal OnHand, decimal Reserved, decimal Available, decimal Incoming);

// ---- Create --------------------------------------------------------------------------------------

/// <param name="WarehouseId">Where goods ship from; required when any line sells an item.</param>
public sealed record CreateSalesOrderCommand(
    Guid CustomerId,
    DateOnly OrderDate,
    Guid? WarehouseId,
    string? Description,
    IReadOnlyList<SalesInvoiceLineInput> Lines,
    DateOnly? RequestedDeliveryDate = null,
    Guid? ContractId = null,
    Guid? SalespersonId = null,
    Guid? DiscountRuleSetId = null,
    InvoiceDiscountType? DiscountType = null,
    decimal DiscountValue = 0m,
    Guid? CompanyId = null,
    string? CurrencyCode = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-orders:write";
}

public sealed class CreateSalesOrderCommandValidator : AbstractValidator<CreateSalesOrderCommand>
{
    public CreateSalesOrderCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.WarehouseId).NotEqual(Guid.Empty).When(x => x.WarehouseId is not null);
        RuleFor(x => x.WarehouseId).NotNull().When(x => x.Lines is not null && x.Lines.Any(l => l.ItemId is not null))
            .WithMessage("An order that sells items needs a warehouse to ship them from.");
        RuleFor(x => x.RequestedDeliveryDate).GreaterThanOrEqualTo(x => x.OrderDate).When(x => x.RequestedDeliveryDate is not null);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.ContractId).NotEqual(Guid.Empty).When(x => x.ContractId is not null);
        RuleFor(x => x.SalespersonId).NotEqual(Guid.Empty).When(x => x.SalespersonId is not null);
        RuleFor(x => x.DiscountRuleSetId).NotEqual(Guid.Empty).When(x => x.DiscountRuleSetId is not null);
        RuleFor(x => x.DiscountType).IsInEnum().When(x => x.DiscountType is not null);
        RuleFor(x => x.DiscountValue).GreaterThanOrEqualTo(0m);
        RuleFor(x => x).Must(x => x.DiscountType is null || x.DiscountRuleSetId is null)
            .WithMessage("The order takes either a manual discount or a discount rule, not both.");
        RuleFor(x => x.Lines).NotEmpty().WithMessage("An order needs at least one line.");
        RuleFor(x => x.Lines.Count).LessThanOrEqualTo(500).When(x => x.Lines is not null);
        RuleForEach(x => x.Lines).SetValidator(new SalesLineInputValidator());
    }
}

public sealed class CreateSalesOrderCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateSalesOrderCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateSalesOrderCommand request, CancellationToken cancellationToken)
    {
        var drafted = await SalesOrderDrafting.DraftAsync(
            dbContext,
            new SalesDocumentHeader(request.CustomerId, request.OrderDate, request.ContractId, request.SalespersonId,
                request.DiscountRuleSetId, request.DiscountType, request.DiscountValue),
            request.WarehouseId, request.RequestedDeliveryDate, request.Description, sourceQuotationId: null, request.Lines,
            cancellationToken, request.CompanyId, request.CurrencyCode, useCustomerCurrency: true);

        if (drafted.IsFailure)
            return Result.Failure<Guid>(drafted.FirstError);

        await SalesOrderDrafting.AddAsync(unitOfWork, dbContext, drafted.Value, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(drafted.Value.Order.Id);
    }
}

// ---- Quotation -> Order ---------------------------------------------------------------------------

/// <summary>
/// Raises a Sales Order from an Accepted quotation without re-keying anything (spec §16, §187 "Quote → Order"):
/// the quotation's customer, contract, salesperson, document discount and every line carry over as keyed and
/// are priced again at the order date by the same Discount Engine. If the rules in force today would charge
/// differently from what the customer accepted, the conversion stops and says which lines moved, unless
/// <paramref name="AcceptPricingChanges"/> records that someone reviewed the new figures.
/// </summary>
public sealed record ConvertQuotationToSalesOrderCommand(
    Guid QuotationId,
    DateOnly OrderDate,
    Guid? WarehouseId,
    DateOnly? RequestedDeliveryDate = null,
    bool AcceptPricingChanges = false) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-orders:write";
}

public sealed class ConvertQuotationToSalesOrderCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<ConvertQuotationToSalesOrderCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ConvertQuotationToSalesOrderCommand request, CancellationToken cancellationToken)
    {
        var quotation = await dbContext.Quotations.Include(q => q.Lines).FirstOrDefaultAsync(q => q.Id == request.QuotationId, cancellationToken);

        if (quotation is null)
            return Result.Failure<Guid>(Error.NotFound("Quotation.NotFound", $"Quotation '{request.QuotationId}' was not found."));

        if (quotation.Status != QuotationStatus.Accepted)
            return Result.Failure<Guid>(Error.Validation("Quotation.NotAccepted", $"Only an Accepted quotation can become a sales order (this one is {quotation.Status})."));

        var sourceLines = quotation.Lines.OrderBy(l => l.LineNumber).ToList();
        var rounding = await RoundingRulesLoader.LoadAsync(dbContext, cancellationToken);

        var drafted = await SalesOrderDrafting.DraftAsync(
            dbContext,
            new SalesDocumentHeader(quotation.CustomerId, request.OrderDate, quotation.ContractId, quotation.SalespersonId,
                quotation.DiscountRuleSetId, quotation.HeaderDiscountType, quotation.HeaderDiscountValue),
            request.WarehouseId, request.RequestedDeliveryDate, quotation.Description, quotation.Id,
            sourceLines.Select(l => SalesDocuments.CarryOver(l, l.RevenueAccountId, l.Quantity, rounding.Line)).ToList(),
            cancellationToken, quotation.CompanyId, quotation.CurrencyCode, useCustomerCurrency: false);

        if (drafted.IsFailure)
            return Result.Failure<Guid>(drafted.FirstError);

        var order = drafted.Value.Order;

        if (!request.AcceptPricingChanges
            && SalesDocuments.Divergence(
                "SalesOrder",
                sourceLines.Select(l => ((PricedSalesLine)l, l.Quantity)).ToList(),
                order.Lines.OrderBy(l => l.LineNumber).ToList()) is { } changed)
        {
            return Result.Failure<Guid>(changed);
        }

        try
        {
            quotation.MarkConverted(order.Id);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Quotation.InvalidTransition", ex.Message));
        }

        await SalesOrderDrafting.AddAsync(unitOfWork, dbContext, drafted.Value, cancellationToken);
        unitOfWork.Repository<Quotation>().Update(quotation);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(order.Id);
    }
}

/// <summary>Which company a sales document belongs to (spec §47): the one asked for, or -- when none is -- the one that
/// owns the warehouse it ships from. A warehouse owned by another company is refused: its stock is on that company's books.</summary>
internal static class SalesDocumentCompany
{
    public static async Task<Result<Guid?>> ResolveAsync(
        IApplicationDbContext dbContext, Guid? companyId, Guid? warehouseId, string errorPrefix, CancellationToken cancellationToken)
    {
        if (companyId is { } requested && !await dbContext.Companies.AsNoTracking().AnyAsync(c => c.Id == requested && c.IsActive, cancellationToken))
            return Result.Failure<Guid?>(Error.Validation($"{errorPrefix}.InvalidCompany", "The specified company does not exist or is deactivated."));

        var warehouseCompany = warehouseId is { } id
            ? await dbContext.WarehouseCompanies.AsNoTracking().Where(w => w.WarehouseId == id).Select(w => (Guid?)w.CompanyId).FirstOrDefaultAsync(cancellationToken)
            : null;

        if (companyId is not null && warehouseCompany is not null && companyId != warehouseCompany)
            return Result.Failure<Guid?>(Error.Validation(
                $"{errorPrefix}.WarehouseOfAnotherCompany", "The warehouse belongs to another company; its stock cannot be sold on this company's books."));

        return Result.Success(companyId ?? warehouseCompany);
    }
}

internal static class SalesOrderDrafting
{
    public sealed record Drafted(SalesOrder Order, DocumentNumberGenerator.Resolution Numbering);

    public static async Task<Result<Drafted>> DraftAsync(
        IApplicationDbContext dbContext,
        SalesDocumentHeader header,
        Guid? warehouseId,
        DateOnly? requestedDeliveryDate,
        string? description,
        Guid? sourceQuotationId,
        IReadOnlyList<SalesInvoiceLineInput> lines,
        CancellationToken cancellationToken,
        Guid? companyId = null,
        string? currencyCode = null,
        bool useCustomerCurrency = false)
    {
        var priced = await SalesDocuments.WithCurrencyAsync(dbContext, header, currencyCode, useCustomerCurrency, cancellationToken);

        if (priced.IsFailure)
            return Result.Failure<Drafted>(priced.FirstError);

        header = priced.Value;

        if (warehouseId is { } id && !await dbContext.Warehouses.AsNoTracking().AnyAsync(w => w.Id == id && w.IsActive, cancellationToken))
            return Result.Failure<Drafted>(Error.Validation("SalesOrder.InvalidWarehouse", "The specified warehouse does not exist or is deactivated."));

        var company = await SalesDocumentCompany.ResolveAsync(dbContext, companyId, warehouseId, "SalesOrder", cancellationToken);

        if (company.IsFailure)
            return Result.Failure<Drafted>(company.FirstError);

        var pricing = await SalesDocuments.ValidateAndPriceAsync(
            dbContext, "SalesOrder", header, lines.Select(SalesDocuments.SpecFrom).ToList(), cancellationToken);

        if (pricing.IsFailure)
            return Result.Failure<Drafted>(pricing.FirstError);

        var numbering = await DocumentNumberGenerator.GenerateNextForDateAsync(
            dbContext, NumberingDocumentType.SalesOrder, header.Date, cancellationToken);

        if (numbering.IsFailure)
            return Result.Failure<Drafted>(numbering.FirstError);

        try
        {
            var order = SalesOrder.Create(
                _ => numbering.Value.Number, header.CustomerId, header.Date, warehouseId, description,
                header.ContractId, header.SalespersonId, requestedDeliveryDate, sourceQuotationId);
            order.SetLines(pricing.Value.Lines, pricing.Value.Discounts);
            order.AssignCompany(company.Value);
            order.SetCurrency(header.CurrencyCode, header.ExchangeRate);

            return Result.Success(new Drafted(order, numbering.Value));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Drafted>(Error.Validation("SalesOrder.Invalid", ex.Message));
        }
    }

    public static async Task AddAsync(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, Drafted drafted, CancellationToken cancellationToken)
    {
        if (drafted.Numbering.IsNewSequence)
            dbContext.BillingNumberingSequences.Add(drafted.Numbering.Sequence);

        await unitOfWork.Repository<SalesOrder>().AddAsync(drafted.Order, cancellationToken);
    }
}

// ---- Lifecycle -----------------------------------------------------------------------------------

/// <summary>Hands the order over for approval. With a published <c>billing-sales-order-approval</c> workflow
/// the platform takes the decision (the order waits in PendingApproval); without one it waits for an inline
/// <see cref="ConfirmSalesOrderCommand"/> -- the same optional-approval policy purchase orders follow.
/// Credit is checked here as well as at confirmation (spec §13 "Block Sales Order"), so an order the customer
/// cannot afford never reaches an approver who would be deciding on something the limit already rules out.</summary>
public sealed record SubmitSalesOrderCommand(Guid Id, bool OverrideCreditLimit = false, bool OverrideSalesControls = false) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:sales-orders:write";
}

public sealed class SubmitSalesOrderCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<SubmitSalesOrderCommand, Result>
{
    public async Task<Result> Handle(SubmitSalesOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await dbContext.SalesOrders.Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == request.Id, cancellationToken);

        if (order is null)
            return SalesOrderMutation.NotFound(request.Id);

        if (order.Status == SalesOrderStatus.Draft)
        {
            var credit = await SalesOrderCredit.EnforceAsync(dbContext, currentUser, clock, order, request.OverrideCreditLimit, cancellationToken);

            if (credit.IsFailure)
                return credit;

            var controls = await SalesOrderCredit.EnforceControlsAsync(dbContext, currentUser, clock, order, request.OverrideSalesControls, cancellationToken);

            if (controls.IsFailure)
                return controls;
        }

        return await SalesOrderMutation.ApplyAsync(unitOfWork, order, o => o.Submit(), cancellationToken);
    }
}

internal static class SalesOrderCredit
{
    public static Task<Result> EnforceAsync(
        IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock, SalesOrder order, bool overrideLimit,
        CancellationToken cancellationToken) =>
        new CreditControl(dbContext, currentUser, clock).EnforceAsync(
            order.CustomerId, CreditDocumentType.SalesOrder, order.Id, order.Number, order.Total, overrideLimit, "SalesOrder", cancellationToken);

    /// <summary>The sales controls (spec §124-125) are checked at the same two points as credit.</summary>
    public static Task<Result> EnforceControlsAsync(
        IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock, SalesOrder order, bool overrideControls,
        CancellationToken cancellationToken) =>
        new SalesControls.SalesControlEngine(dbContext, currentUser, clock).EnforceAsync(
            SalesControls.SalesControlDocuments.ForOrder(order), overrideControls, "SalesOrder", cancellationToken);
}

/// <summary>
/// Confirms a submitted order (spec §16 "Order Confirmation") and reserves its goods straight away (spec
/// §126) -- a separate permission from drafting, so the person who takes an order is not the one who commits
/// the business to it (spec §58). An order waiting on a workflow is confirmed by that workflow's outcome, not here.
/// Credit is checked again because other orders and invoices may have used the customer's room since submission.
/// </summary>
public sealed record ConfirmSalesOrderCommand(Guid Id, bool OverrideCreditLimit = false, bool OverrideSalesControls = false) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:sales-orders:approve";
}

public sealed class ConfirmSalesOrderCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IInventoryConcurrencyLock concurrencyLock,
    IDocumentNumberGenerator documentNumberGenerator,
    ICurrentUserService currentUser,
    IDateTimeProvider clock)
    : IRequestHandler<ConfirmSalesOrderCommand, Result>
{
    public async Task<Result> Handle(ConfirmSalesOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await dbContext.SalesOrders.Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == request.Id, cancellationToken);

        if (order is null)
            return SalesOrderMutation.NotFound(request.Id);

        if (order.Status == SalesOrderStatus.PendingApproval)
            return Result.Failure(Error.Validation("SalesOrder.AwaitingWorkflow", "This order is waiting on its approval workflow, which will confirm or reject it."));

        if (order.Status == SalesOrderStatus.Submitted)
        {
            var credit = await SalesOrderCredit.EnforceAsync(dbContext, currentUser, clock, order, request.OverrideCreditLimit, cancellationToken);

            if (credit.IsFailure)
                return credit;

            var controls = await SalesOrderCredit.EnforceControlsAsync(dbContext, currentUser, clock, order, request.OverrideSalesControls, cancellationToken);

            if (controls.IsFailure)
                return controls;
        }

        try
        {
            order.Confirm(clock.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("SalesOrder.InvalidTransition", ex.Message));
        }

        unitOfWork.Repository<SalesOrder>().Update(order);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await new SalesOrderStock(dbContext, unitOfWork, concurrencyLock, documentNumberGenerator, currentUser, clock)
            .ReserveOpenQuantitiesAsync(order, cancellationToken);

        return Result.Success();
    }
}

/// <summary>Reserves whatever of a confirmed order's goods is still unheld and has since become available.</summary>
public sealed record ReserveSalesOrderStockCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:sales-orders:write";
}

public sealed class ReserveSalesOrderStockCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IInventoryConcurrencyLock concurrencyLock,
    IDocumentNumberGenerator documentNumberGenerator,
    ICurrentUserService currentUser,
    IDateTimeProvider clock)
    : IRequestHandler<ReserveSalesOrderStockCommand, Result>
{
    public async Task<Result> Handle(ReserveSalesOrderStockCommand request, CancellationToken cancellationToken)
    {
        var order = await dbContext.SalesOrders.Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == request.Id, cancellationToken);

        if (order is null)
            return SalesOrderMutation.NotFound(request.Id);

        if (order.Status is not (SalesOrderStatus.Confirmed or SalesOrderStatus.Reserved or SalesOrderStatus.PartiallyDelivered))
            return Result.Failure(Error.Validation("SalesOrder.InvalidTransition", $"Cannot reserve stock for a sales order in {order.Status} status."));

        await new SalesOrderStock(dbContext, unitOfWork, concurrencyLock, documentNumberGenerator, currentUser, clock)
            .ReserveOpenQuantitiesAsync(order, cancellationToken);

        return Result.Success();
    }
}

/// <summary>Cancels an order nothing has shipped or been billed against, giving back any stock held for it.</summary>
public sealed record CancelSalesOrderCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:sales-orders:write";
}

public sealed class CancelSalesOrderCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IInventoryConcurrencyLock concurrencyLock,
    IDocumentNumberGenerator documentNumberGenerator,
    ICurrentUserService currentUser,
    IDateTimeProvider clock)
    : IRequestHandler<CancelSalesOrderCommand, Result>
{
    public async Task<Result> Handle(CancelSalesOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await dbContext.SalesOrders.Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == request.Id, cancellationToken);

        if (order is null)
            return SalesOrderMutation.NotFound(request.Id);

        if (order.Lines.Any(l => l.DeliveredQuantity > 0 || l.InvoicedQuantity > 0) || order.Status == SalesOrderStatus.Cancelled)
            return Result.Failure(Error.Validation("SalesOrder.InvalidTransition", $"Cannot cancel a sales order in {order.Status} status that has been delivered or invoiced against."));

        await new SalesOrderStock(dbContext, unitOfWork, concurrencyLock, documentNumberGenerator, currentUser, clock)
            .ReleaseAllAsync(order, cancellationToken);

        return await SalesOrderMutation.ApplyAsync(unitOfWork, order, o => o.Cancel(clock.UtcNow), cancellationToken);
    }
}

internal static class SalesOrderMutation
{
    public static Result NotFound(Guid id) => Result.Failure(Error.NotFound("SalesOrder.NotFound", $"Sales order '{id}' was not found."));

    public static async Task<Result> ApplyAsync(
        IUnitOfWork unitOfWork, IApplicationDbContext dbContext, Guid id, Action<SalesOrder> change, CancellationToken cancellationToken)
    {
        var order = await dbContext.SalesOrders.Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

        return order is null ? NotFound(id) : await ApplyAsync(unitOfWork, order, change, cancellationToken);
    }

    public static async Task<Result> ApplyAsync(IUnitOfWork unitOfWork, SalesOrder order, Action<SalesOrder> change, CancellationToken cancellationToken)
    {
        try
        {
            change(order);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("SalesOrder.InvalidTransition", ex.Message));
        }

        unitOfWork.Repository<SalesOrder>().Update(order);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Queries -------------------------------------------------------------------------------------

/// <summary>CompanyId is forced to the caller's own assigned data scope where a restriction applies (spec §60),
/// regardless of what is asked for here.</summary>
public sealed record ListSalesOrdersQuery(Guid? CustomerId = null, SalesOrderStatus? Status = null)
    : IQuery<Result<IReadOnlyList<SalesOrderDto>>>, IRequirePermission, ICompanyScopedQuery
{
    public string PermissionCode => "billing:sales-orders:read";

    public Guid? CompanyId { get; set; }
}

public sealed class ListSalesOrdersQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSalesOrdersQuery, Result<IReadOnlyList<SalesOrderDto>>>
{
    public async Task<Result<IReadOnlyList<SalesOrderDto>>> Handle(ListSalesOrdersQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.SalesOrders.AsNoTracking().Include(o => o.Lines).AsQueryable();

        if (request.CustomerId is { } customerId)
            query = query.Where(o => o.CustomerId == customerId);

        if (request.CompanyId is { } companyId)
            query = query.Where(o => o.CompanyId == companyId);

        if (request.Status is { } status)
            query = query.Where(o => o.Status == status);

        var orders = await query.OrderByDescending(o => o.OrderDate).ThenByDescending(o => o.Number).ToListAsync(cancellationToken);

        var customerIds = orders.Select(o => o.CustomerId).Distinct().ToList();
        var customers = await dbContext.Customers.AsNoTracking()
            .Where(c => customerIds.Contains(c.Id))
            .Select(c => new { c.Id, c.Code, c.Name })
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        var warehouseIds = orders.Select(o => o.WarehouseId).OfType<Guid>().Distinct().ToList();
        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .Select(w => new { w.Id, w.Name })
            .ToDictionaryAsync(w => w.Id, w => w.Name, cancellationToken);

        var lines = await SalesDocuments.LineDtosAsync(dbContext, orders.SelectMany(o => o.Lines), cancellationToken);
        var linesById = lines.ToDictionary(l => l.Id);

        var dtos = orders.Select(o => new SalesOrderDto(
            o.Id, o.Number, o.CustomerId, customers[o.CustomerId].Code, customers[o.CustomerId].Name, o.OrderDate,
            o.WarehouseId, o.WarehouseId is { } w ? warehouses.GetValueOrDefault(w) : null, o.RequestedDeliveryDate,
            o.SourceQuotationId, o.Description, o.ContractId, o.SalespersonId, o.DiscountRuleSetId, o.HeaderDiscountType,
            o.HeaderDiscountValue, o.Subtotal, o.DiscountTotal, o.TaxTotal, o.Total, o.Status, o.ConfirmedAt, o.CancelledAt,
            o.Lines.OrderBy(l => l.LineNumber).Select(l => linesById[l.Id]).ToList(), o.CompanyId, o.CurrencyCode, o.ExchangeRate)).ToList();

        return Result.Success<IReadOnlyList<SalesOrderDto>>(dtos);
    }
}

public sealed record GetSalesItemAvailabilityQuery(Guid ItemId, Guid WarehouseId)
    : IQuery<Result<SalesItemAvailabilityDto>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-orders:read";
}

/// <summary>
/// On Hand / Reserved / Available / Incoming for one item (spec §126). Reserved and Available are the
/// ledger's own buckets, so a hard hold shows up here the moment it is taken; Incoming is what approved
/// purchase orders into the warehouse still owe.
/// </summary>
public sealed class GetSalesItemAvailabilityQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetSalesItemAvailabilityQuery, Result<SalesItemAvailabilityDto>>
{
    private static readonly PurchaseOrderStatus[] OpenOrderStatuses =
    [
        PurchaseOrderStatus.Approved, PurchaseOrderStatus.Sent, PurchaseOrderStatus.SupplierConfirmed, PurchaseOrderStatus.PartiallyReceived,
    ];

    public async Task<Result<SalesItemAvailabilityDto>> Handle(GetSalesItemAvailabilityQuery request, CancellationToken cancellationToken)
    {
        var balances = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == request.ItemId && b.WarehouseId == request.WarehouseId)
            .Select(b => new { b.StockStatus, b.QuantityOnHand })
            .ToListAsync(cancellationToken);

        var openLines = await dbContext.PurchaseOrders.AsNoTracking()
            .Where(p => p.WarehouseId == request.WarehouseId && OpenOrderStatuses.Contains(p.Status))
            .SelectMany(p => p.Lines)
            .Where(l => l.ItemId == request.ItemId)
            .Select(l => new { l.OrderedQuantity, l.BonusQuantity, l.ReceivedQuantity, l.RejectedQuantity, l.ReturnedQuantity })
            .ToListAsync(cancellationToken);

        var incoming = openLines.Sum(l => Math.Max(0m, l.OrderedQuantity + (l.BonusQuantity ?? 0m) - l.ReceivedQuantity + l.RejectedQuantity + l.ReturnedQuantity));

        return Result.Success(new SalesItemAvailabilityDto(
            request.ItemId,
            request.WarehouseId,
            OnHand: balances.Where(b => b.StockStatus != StockStatus.InTransit).Sum(b => b.QuantityOnHand),
            Reserved: balances.Where(b => b.StockStatus == StockStatus.Reserved).Sum(b => b.QuantityOnHand),
            Available: balances.Where(b => b.StockStatus == StockStatus.Available).Sum(b => b.QuantityOnHand),
            Incoming: incoming));
    }
}
