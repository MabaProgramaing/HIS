using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.SupplierContracts;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record SupplierContractVolumeBreakDto(Guid Id, decimal MinimumQuantity, decimal Price);

public sealed record SupplierContractLineDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    decimal ContractPrice,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    decimal? MinimumOrderQuantity,
    Guid? SubstituteItemId,
    string? SubstituteItemName,
    bool IsInForce,
    IReadOnlyList<SupplierContractVolumeBreakDto> VolumeBreaks);

public sealed record SupplierContractDto(
    Guid Id,
    string ContractNumber,
    Guid SupplierId,
    string SupplierName,
    string? SupplierArabicName,
    string CurrencyCode,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    SupplierContractStatus Status,
    bool IsActiveToday,
    string? PaymentTerms,
    string? DeliveryTerms,
    Guid? FacilityWarehouseId,
    string? FacilityWarehouseName,
    string? Notes,
    string? TerminationReason,
    int LineCount,
    DateTimeOffset CreatedAt);

public sealed record SupplierContractDetailDto(
    SupplierContractDto Header,
    IReadOnlyList<SupplierContractLineDto> Lines);

/// <summary>One purchase order line whose price departed from the contract in force (spec §27.3).</summary>
public sealed record PriceVarianceLineDto(
    Guid PurchaseOrderId,
    string PurchaseOrderNumber,
    Guid PurchaseOrderLineId,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    Guid SupplierId,
    string SupplierName,
    Guid ContractId,
    string ContractNumber,
    decimal ContractPrice,
    decimal OrderedPrice,
    decimal VariancePercent,
    decimal OrderedQuantity,
    DateTimeOffset CreatedAt);

// ---- Create ------------------------------------------------------------------------------------

public sealed record CreateSupplierContractCommand(
    string ContractNumber,
    Guid SupplierId,
    string CurrencyCode,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo = null,
    string? PaymentTerms = null,
    string? DeliveryTerms = null,
    Guid? FacilityWarehouseId = null,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IWarehouseScopedCommand
{
    public string PermissionCode => "inventory:contracts:write";

    public string EntityName => "SupplierContract";

    public IEnumerable<Guid?> WarehouseIds => [FacilityWarehouseId];
}

public sealed class CreateSupplierContractCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateSupplierContractCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateSupplierContractCommand request, CancellationToken cancellationToken)
    {
        if (!await dbContext.Suppliers.AsNoTracking().AnyAsync(s => s.Id == request.SupplierId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("SupplierContract.InvalidSupplier", "The specified supplier does not exist."));

        if (request.FacilityWarehouseId is { } warehouseId
            && !await dbContext.Warehouses.AsNoTracking().AnyAsync(w => w.Id == warehouseId, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation("SupplierContract.InvalidWarehouse", "The specified facility does not exist."));
        }

        var number = request.ContractNumber.Trim();

        if (await dbContext.SupplierContracts.AsNoTracking().AnyAsync(c => c.ContractNumber == number, cancellationToken))
            return Result.Failure<Guid>(Error.Conflict("SupplierContract.DuplicateNumber", "A contract with that number already exists."));

        SupplierContract contract;

        try
        {
            contract = SupplierContract.Create(
                number, request.SupplierId, request.CurrencyCode, request.EffectiveFrom, request.EffectiveTo,
                request.PaymentTerms, request.DeliveryTerms, request.FacilityWarehouseId, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("SupplierContract.Invalid", ex.Message));
        }

        await unitOfWork.Repository<SupplierContract>().AddAsync(contract, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(contract.Id);
    }
}

// ---- Lines ---------------------------------------------------------------------------------------

public sealed record AddSupplierContractLineCommand(
    Guid ContractId,
    Guid ItemId,
    decimal ContractPrice,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo = null,
    decimal? MinimumOrderQuantity = null,
    Guid? SubstituteItemId = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:contracts:write";

    public string EntityName => "SupplierContract";
}

public sealed class AddSupplierContractLineCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<AddSupplierContractLineCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddSupplierContractLineCommand request, CancellationToken cancellationToken)
    {
        var contract = await dbContext.SupplierContracts
            .Include(c => c.Lines)
            .FirstOrDefaultAsync(c => c.Id == request.ContractId, cancellationToken);

        if (contract is null)
            return Result.Failure<Guid>(Error.NotFound("SupplierContract.NotFound", "The specified contract does not exist."));

        if (!await dbContext.Items.AsNoTracking().AnyAsync(i => i.Id == request.ItemId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("SupplierContract.InvalidItem", "The specified item does not exist."));

        if (contract.LineFor(request.ItemId, request.EffectiveFrom) is not null)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "SupplierContract.OverlappingPrice",
                "This contract already prices that item on that date. Reprice it instead, so the change is effective-dated."));
        }

        SupplierContractLine line;

        try
        {
            line = contract.AddLine(
                request.ItemId, request.ContractPrice, request.EffectiveFrom, request.EffectiveTo,
                request.MinimumOrderQuantity, request.SubstituteItemId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("SupplierContract.InvalidLine", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("SupplierContract.InvalidState", ex.Message));
        }

        // The line is added into a field-backed collection, so EF would otherwise track it as a
        // modification of the parent rather than as a new row.
        dbContext.SupplierContractLines.Add(line);

        unitOfWork.Repository<SupplierContract>().Update(contract);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(line.Id);
    }
}

public sealed record AddVolumeBreakCommand(Guid ContractId, Guid LineId, decimal MinimumQuantity, decimal Price)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:contracts:write";

    public string EntityName => "SupplierContract";
}

public sealed class AddVolumeBreakCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<AddVolumeBreakCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddVolumeBreakCommand request, CancellationToken cancellationToken)
    {
        var contract = await dbContext.SupplierContracts
            .Include(c => c.Lines).ThenInclude(l => l.VolumeBreaks)
            .FirstOrDefaultAsync(c => c.Id == request.ContractId, cancellationToken);

        if (contract is null)
            return Result.Failure<Guid>(Error.NotFound("SupplierContract.NotFound", "The specified contract does not exist."));

        var line = contract.Lines.FirstOrDefault(l => l.Id == request.LineId);

        if (line is null)
            return Result.Failure<Guid>(Error.NotFound("SupplierContract.LineNotFound", "That line does not belong to this contract."));

        SupplierContractVolumeBreak volumeBreak;

        try
        {
            volumeBreak = line.AddVolumeBreak(request.MinimumQuantity, request.Price);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("SupplierContract.InvalidVolumeBreak", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("SupplierContract.DuplicateVolumeBreak", ex.Message));
        }

        dbContext.SupplierContractVolumeBreaks.Add(volumeBreak);

        unitOfWork.Repository<SupplierContract>().Update(contract);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(volumeBreak.Id);
    }
}

/// <summary>
/// Changes a contract price from a date forward (spec §27.3). Never an overwrite: the current line
/// is closed and a successor opens, so a purchase order raised under the old price can still explain
/// itself.
/// </summary>
public sealed record RepriceSupplierContractLineCommand(
    Guid ContractId, Guid ItemId, decimal NewPrice, DateOnly EffectiveFrom)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:contracts:write";

    public string EntityName => "SupplierContract";
}

public sealed class RepriceSupplierContractLineCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<RepriceSupplierContractLineCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RepriceSupplierContractLineCommand request, CancellationToken cancellationToken)
    {
        var contract = await dbContext.SupplierContracts
            .Include(c => c.Lines).ThenInclude(l => l.VolumeBreaks)
            .FirstOrDefaultAsync(c => c.Id == request.ContractId, cancellationToken);

        if (contract is null)
            return Result.Failure<Guid>(Error.NotFound("SupplierContract.NotFound", "The specified contract does not exist."));

        SupplierContractLine successor;

        try
        {
            successor = contract.Reprice(request.ItemId, request.NewPrice, request.EffectiveFrom);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("SupplierContract.InvalidReprice", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("SupplierContract.InvalidState", ex.Message));
        }

        dbContext.SupplierContractLines.Add(successor);

        unitOfWork.Repository<SupplierContract>().Update(contract);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(successor.Id);
    }
}

// ---- Lifecycle -----------------------------------------------------------------------------------

public sealed record ActivateSupplierContractCommand(Guid Id)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:contracts:approve";

    public string EntityName => "SupplierContract";

    public string? EntityId => Id.ToString();
}

public sealed class ActivateSupplierContractCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<ActivateSupplierContractCommand, Result>
{
    public async Task<Result> Handle(ActivateSupplierContractCommand request, CancellationToken cancellationToken)
    {
        var contract = await dbContext.SupplierContracts
            .Include(c => c.Lines)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (contract is null)
            return Result.Failure(Error.NotFound("SupplierContract.NotFound", "The specified contract does not exist."));

        try
        {
            contract.Activate();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("SupplierContract.InvalidState", ex.Message));
        }

        unitOfWork.Repository<SupplierContract>().Update(contract);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed record TerminateSupplierContractCommand(Guid Id, string Reason)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:contracts:approve";

    public string EntityName => "SupplierContract";

    public string? EntityId => Id.ToString();
}

public sealed class TerminateSupplierContractCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<TerminateSupplierContractCommand, Result>
{
    public async Task<Result> Handle(TerminateSupplierContractCommand request, CancellationToken cancellationToken)
    {
        var contract = await dbContext.SupplierContracts
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (contract is null)
            return Result.Failure(Error.NotFound("SupplierContract.NotFound", "The specified contract does not exist."));

        try
        {
            contract.Terminate(request.Reason);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("SupplierContract.InvalidTermination", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("SupplierContract.InvalidState", ex.Message));
        }

        unitOfWork.Repository<SupplierContract>().Update(contract);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Supplier standing (spec §26.1) --------------------------------------------------------------

public sealed record SetSupplierStandingCommand(
    Guid SupplierId, SupplierStanding Standing, DateOnly EffectiveFrom, string? Reason)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:suppliers:write";

    public string EntityName => "Supplier";

    public string? EntityId => SupplierId.ToString();
}

public sealed class SetSupplierStandingCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SetSupplierStandingCommand, Result>
{
    public async Task<Result> Handle(SetSupplierStandingCommand request, CancellationToken cancellationToken)
    {
        var supplier = await dbContext.Suppliers.FirstOrDefaultAsync(s => s.Id == request.SupplierId, cancellationToken);

        if (supplier is null)
            return Result.Failure(Error.NotFound("Supplier.NotFound", "The specified supplier does not exist."));

        try
        {
            supplier.SetStanding(request.Standing, request.EffectiveFrom, request.Reason);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("Supplier.InvalidStanding", ex.Message));
        }

        unitOfWork.Repository<Supplier>().Update(supplier);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Queries -------------------------------------------------------------------------------------

public sealed record ListSupplierContractsQuery(Guid? SupplierId, SupplierContractStatus? Status, bool ActiveOnly)
    : IQuery<Result<IReadOnlyList<SupplierContractDto>>>, IRequirePermission, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:contracts:read";
}

public sealed class ListSupplierContractsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSupplierContractsQuery, Result<IReadOnlyList<SupplierContractDto>>>
{
    public async Task<Result<IReadOnlyList<SupplierContractDto>>> Handle(
        ListSupplierContractsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.SupplierContracts.AsNoTracking().Include(c => c.Lines).AsQueryable();

        if (request.SupplierId is { } supplierId)
            query = query.Where(c => c.SupplierId == supplierId);

        if (request.Status is { } status)
            query = query.Where(c => c.Status == status);

        var contracts = await query.ToListAsync(cancellationToken);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // §27.3: an expired contract stays readable but is never treated as active, so this filter
        // runs on IsActiveOn rather than on Status alone.
        if (request.ActiveOnly)
            contracts = contracts.Where(c => c.IsActiveOn(today)).ToList();

        var suppliers = await dbContext.Suppliers.AsNoTracking()
            .Select(s => new { s.Id, s.Name, s.ArabicName })
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Select(w => new { w.Id, w.Name })
            .ToDictionaryAsync(w => w.Id, cancellationToken);

        var result = contracts
            .OrderByDescending(c => c.EffectiveFrom)
            .ThenBy(c => c.ContractNumber)
            .Select(c => ToDto(c, suppliers.GetValueOrDefault(c.SupplierId)?.Name ?? "-",
                suppliers.GetValueOrDefault(c.SupplierId)?.ArabicName,
                c.FacilityWarehouseId is { } id ? warehouses.GetValueOrDefault(id)?.Name : null,
                today))
            .ToList();

        return Result.Success<IReadOnlyList<SupplierContractDto>>(result);
    }

    internal static SupplierContractDto ToDto(
        SupplierContract c, string supplierName, string? supplierArabicName, string? facilityName, DateOnly today) =>
        new(
            c.Id, c.ContractNumber, c.SupplierId, supplierName, supplierArabicName, c.CurrencyCode,
            c.EffectiveFrom, c.EffectiveTo, c.Status, c.IsActiveOn(today), c.PaymentTerms, c.DeliveryTerms,
            c.FacilityWarehouseId, facilityName, c.Notes, c.TerminationReason, c.Lines.Count, c.CreatedAt);
}

public sealed record GetSupplierContractByIdQuery(Guid Id)
    : IQuery<Result<SupplierContractDetailDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:contracts:read";
}

public sealed class GetSupplierContractByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetSupplierContractByIdQuery, Result<SupplierContractDetailDto>>
{
    public async Task<Result<SupplierContractDetailDto>> Handle(
        GetSupplierContractByIdQuery request, CancellationToken cancellationToken)
    {
        var contract = await dbContext.SupplierContracts.AsNoTracking()
            .Include(c => c.Lines).ThenInclude(l => l.VolumeBreaks)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (contract is null)
            return Result.Failure<SupplierContractDetailDto>(
                Error.NotFound("SupplierContract.NotFound", "The specified contract does not exist."));

        var supplier = await dbContext.Suppliers.AsNoTracking()
            .Where(s => s.Id == contract.SupplierId)
            .Select(s => new { s.Name, s.ArabicName })
            .FirstOrDefaultAsync(cancellationToken);

        string? facilityName = null;

        if (contract.FacilityWarehouseId is { } warehouseId)
        {
            facilityName = await dbContext.Warehouses.AsNoTracking()
                .Where(w => w.Id == warehouseId).Select(w => w.Name).FirstOrDefaultAsync(cancellationToken);
        }

        var itemIds = contract.Lines.Select(l => l.ItemId)
            .Concat(contract.Lines.Where(l => l.SubstituteItemId is not null).Select(l => l.SubstituteItemId!.Value))
            .Distinct().ToList();

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var lines = contract.Lines
            .OrderBy(l => items.GetValueOrDefault(l.ItemId)?.Code)
            .ThenBy(l => l.EffectiveFrom)
            .Select(l =>
            {
                var item = items.GetValueOrDefault(l.ItemId);

                return new SupplierContractLineDto(
                    l.Id, l.ItemId, item?.Code ?? "-", item?.Name ?? "-", item?.ArabicName,
                    l.ContractPrice, l.EffectiveFrom, l.EffectiveTo, l.MinimumOrderQuantity,
                    l.SubstituteItemId,
                    l.SubstituteItemId is { } sid ? items.GetValueOrDefault(sid)?.Name : null,
                    l.IsInForceOn(today),
                    l.VolumeBreaks
                        .OrderBy(b => b.MinimumQuantity)
                        .Select(b => new SupplierContractVolumeBreakDto(b.Id, b.MinimumQuantity, b.Price))
                        .ToList());
            })
            .ToList();

        var header = ListSupplierContractsQueryHandler.ToDto(
            contract, supplier?.Name ?? "-", supplier?.ArabicName, facilityName, today);

        return Result.Success(new SupplierContractDetailDto(header, lines));
    }
}

/// <summary>
/// Purchase order lines flagged against their contract (spec §27.3, and the §43 "Supplier Contract
/// Variance" scenario). A buyer's worklist rather than a block.
/// </summary>
public sealed record ListPriceVariancesQuery(Guid? SupplierId)
    : IQuery<Result<IReadOnlyList<PriceVarianceLineDto>>>, IRequirePermission, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:contracts:read";
}

public sealed class ListPriceVariancesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPriceVariancesQuery, Result<IReadOnlyList<PriceVarianceLineDto>>>
{
    public async Task<Result<IReadOnlyList<PriceVarianceLineDto>>> Handle(
        ListPriceVariancesQuery request, CancellationToken cancellationToken)
    {
        var lines = await dbContext.PurchaseOrderLines.AsNoTracking()
            .Where(l => l.HasPriceVariance)
            .Select(l => new
            {
                l.Id,
                l.PurchaseOrderId,
                l.ItemId,
                l.SupplierContractId,
                l.ContractPrice,
                l.UnitCost,
                l.PriceVariancePercent,
                l.OrderedQuantity,
            })
            .ToListAsync(cancellationToken);

        if (lines.Count == 0)
            return Result.Success<IReadOnlyList<PriceVarianceLineDto>>([]);

        var orderIds = lines.Select(l => l.PurchaseOrderId).Distinct().ToList();

        var orders = await dbContext.PurchaseOrders.AsNoTracking()
            .Where(o => orderIds.Contains(o.Id))
            .Select(o => new { o.Id, o.Number, o.SupplierId, o.CreatedAt })
            .ToDictionaryAsync(o => o.Id, cancellationToken);

        var itemIds = lines.Select(l => l.ItemId).Distinct().ToList();

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var contractIds = lines.Where(l => l.SupplierContractId is not null)
            .Select(l => l.SupplierContractId!.Value).Distinct().ToList();

        var contracts = await dbContext.SupplierContracts.AsNoTracking()
            .Where(c => contractIds.Contains(c.Id))
            .Select(c => new { c.Id, c.ContractNumber })
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        var suppliers = await dbContext.Suppliers.AsNoTracking()
            .Select(s => new { s.Id, s.Name })
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        var result = lines
            .Where(l => orders.ContainsKey(l.PurchaseOrderId) && l.SupplierContractId is not null)
            .Select(l =>
            {
                var order = orders[l.PurchaseOrderId];
                var item = items.GetValueOrDefault(l.ItemId);

                return new PriceVarianceLineDto(
                    order.Id, order.Number, l.Id, l.ItemId,
                    item?.Code ?? "-", item?.Name ?? "-", item?.ArabicName,
                    order.SupplierId, suppliers.GetValueOrDefault(order.SupplierId)?.Name ?? "-",
                    l.SupplierContractId!.Value,
                    contracts.GetValueOrDefault(l.SupplierContractId!.Value)?.ContractNumber ?? "-",
                    l.ContractPrice ?? 0m, l.UnitCost ?? 0m, l.PriceVariancePercent ?? 0m,
                    l.OrderedQuantity, order.CreatedAt);
            })
            .Where(v => request.SupplierId is null || v.SupplierId == request.SupplierId)
            // Materialized before sorting: CreatedAt is a DateTimeOffset, which SQLite cannot order by.
            .OrderByDescending(v => Math.Abs(v.VariancePercent))
            .ToList();

        return Result.Success<IReadOnlyList<PriceVarianceLineDto>>(result);
    }
}
