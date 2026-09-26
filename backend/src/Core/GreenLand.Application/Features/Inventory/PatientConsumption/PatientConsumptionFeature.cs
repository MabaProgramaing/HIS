using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.PatientConsumption;

using PatientConsumptionEntity = GreenLand.Domain.Entities.Inventory.PatientConsumption;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record PatientConsumptionDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    Guid? StockLotId,
    string? LotNumber,
    Guid? StockSerialId,
    decimal Quantity,
    Guid SourceWarehouseId,
    string SourceWarehouseName,
    string? SourceWarehouseArabicName,
    DateTimeOffset ConsumedAt,
    ConsumptionSource Source,
    PatientConsumptionStatus Status,
    Guid? PatientId,
    Guid? EncounterId,
    Guid? ProcedureId,
    Guid? DepartmentId,
    string? CostCenterReference,
    string? ReversalReason,
    DateTimeOffset? ReversedAt);

// ---- Shared posting logic ---------------------------------------------------------------------

/// <summary>
/// The stock movement behind a consumption. Shared by the EMR and pharmacy paths because the ledger
/// effect is identical — what differs is the validation each source requires beforehand.
/// </summary>
internal static class ConsumptionPosting
{
    internal static async Task<Result<Guid>> RecordAsync(
        IUnitOfWork unitOfWork,
        IApplicationDbContext dbContext,
        IInventoryConcurrencyLock concurrencyLock,
        RecordConsumptionInput input,
        ConsumptionSource source,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        if (input.Quantity <= 0)
            return Result.Failure<Guid>(Error.Validation("PatientConsumption.InvalidQuantity", "Consumed quantity must be positive."));

        var item = await dbContext.Items.AsNoTracking()
            .Where(i => i.Id == input.ItemId)
            .Select(i => new { i.Id, i.Code, i.BaseUomId })
            .FirstOrDefaultAsync(cancellationToken);

        if (item is null)
            return Result.Failure<Guid>(Error.Validation("PatientConsumption.InvalidItem", "The specified item does not exist."));

        if (!await dbContext.Warehouses.AsNoTracking().AnyAsync(w => w.Id == input.SourceWarehouseId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("PatientConsumption.InvalidWarehouse", "The specified warehouse does not exist."));

        // A named batch must exist and be issuable, whatever system reports the consumption -- the
        // pharmacy path checked this and the EMR/theatre path did not (HIS-046). Availability below
        // is per lot already; recall and expiry are the lot's own.
        if (input.StockLotId is { } namedLotId)
        {
            var lot = await dbContext.StockLots.AsNoTracking()
                .Where(l => l.Id == namedLotId && l.ItemId == input.ItemId)
                .Select(l => new { l.LotNumber, l.ExpiryDate, l.IsRecallBlocked })
                .FirstOrDefaultAsync(cancellationToken);

            if (lot is null)
                return Result.Failure<Guid>(Error.Validation("PatientConsumption.UnknownLot", "The specified lot does not exist for this item."));

            if (lot.IsRecallBlocked)
            {
                return Result.Failure<Guid>(Error.Conflict(
                    "PatientConsumption.LotRecallBlocked", $"Lot {lot.LotNumber} is blocked by a recall and must not be consumed."));
            }

            if (lot.ExpiryDate is { } expiry && expiry <= today)
            {
                return Result.Failure<Guid>(Error.Conflict(
                    "PatientConsumption.LotExpired", $"Lot {lot.LotNumber} expired on {expiry:yyyy-MM-dd} and must not be consumed."));
            }
        }

        await concurrencyLock.AcquireAsync(input.ItemId, input.SourceWarehouseId, cancellationToken);

        // Consumption deducts from Available: stock already issued to a ward sits in that ward's
        // Available balance, which is the warehouse the caller names.
        var available = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == input.ItemId
                        && b.WarehouseId == input.SourceWarehouseId
                        && b.StockLotId == input.StockLotId
                        && b.StockStatus == StockStatus.Available)
            .SumAsync(b => b.QuantityOnHand, cancellationToken);

        if (available < input.Quantity)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "PatientConsumption.InsufficientStock",
                $"Cannot consume {input.Quantity} of {item.Code}; only {available} is available."));
        }

        var lotNumber = input.StockLotId is { } lotId
            ? await dbContext.StockLots.AsNoTracking().Where(l => l.Id == lotId).Select(l => l.LotNumber).FirstOrDefaultAsync(cancellationToken)
            : null;

        var consumption = PatientConsumptionEntity.Create(
            input.ItemId, input.Quantity, item.BaseUomId, input.SourceWarehouseId, input.ConsumedAt, source,
            input.StockLotId, lotNumber, input.StockSerialId,
            confirmedByActorId: input.ConfirmedByActorId,
            patientId: input.PatientId,
            encounterId: input.EncounterId,
            admissionId: input.AdmissionId,
            procedureId: input.ProcedureId,
            departmentId: input.DepartmentId,
            orderingProviderId: input.OrderingProviderId,
            costCenterReference: input.CostCenterReference,
            correlationId: input.CorrelationId);

        var issue = InventoryTransaction.Create(
            InventoryTransactionType.Issue,
            input.ItemId,
            input.SourceWarehouseId,
            input.Quantity,
            referenceNumber: input.ReferenceNumber,
            reasonCode: $"PATIENT_CONSUMPTION_{source.ToString().ToUpperInvariant()}",
            lotNumber: lotNumber,
            stockLotId: input.StockLotId,
            stockSerialId: input.StockSerialId,
            stockStatus: StockStatus.Available);

        consumption.AttachIssueTransaction(issue.Id);

        await unitOfWork.Repository<PatientConsumptionEntity>().AddAsync(consumption, cancellationToken);
        await unitOfWork.Repository<InventoryTransaction>().AddAsync(issue, cancellationToken);
        await StockBalanceProjector.ApplyAsync(dbContext, issue, cancellationToken);
        await InventoryCostProjector.ApplyAsync(dbContext, issue, cancellationToken);

        return Result.Success(consumption.Id);
    }
}

/// <summary>The fields every consumption source supplies, whatever validation it needs first.</summary>
public sealed record RecordConsumptionInput(
    Guid ItemId,
    decimal Quantity,
    Guid SourceWarehouseId,
    DateTimeOffset ConsumedAt,
    Guid? StockLotId = null,
    Guid? StockSerialId = null,
    Guid? ConfirmedByActorId = null,
    Guid? PatientId = null,
    Guid? EncounterId = null,
    Guid? AdmissionId = null,
    Guid? ProcedureId = null,
    Guid? DepartmentId = null,
    Guid? OrderingProviderId = null,
    string? CostCenterReference = null,
    string? ReferenceNumber = null,
    string? CorrelationId = null);

// ---- Inbound: EMR / OR --------------------------------------------------------------------------

public sealed record RecordPatientConsumptionCommand(
    string MessageId,
    RecordConsumptionInput Consumption,
    ConsumptionSource Source = ConsumptionSource.Emr)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:integration:consume";

    public string EntityName => "PatientConsumption";
}

/// <summary>
/// Records consumption reported by the EMR or theatre system (spec §12.2). Inbox-guarded: a
/// redelivered message is acknowledged without deducting stock a second time, which matters because
/// at-least-once delivery is the normal case, not an error condition (spec §40.2).
///
/// This is an inventory-side contract only. Nothing here reaches into EMR or OR.
/// </summary>
public sealed class RecordPatientConsumptionCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IInventoryConcurrencyLock concurrencyLock,
    IDateTimeProvider dateTimeProvider,
    IInboxGuard inboxGuard)
    : IRequestHandler<RecordPatientConsumptionCommand, Result<Guid>>
{
    private const string Source = "clinical";

    public async Task<Result<Guid>> Handle(RecordPatientConsumptionCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.MessageId))
            return Result.Failure<Guid>(Error.Validation("PatientConsumption.MissingMessageId", "An inbound message needs an id for idempotency."));

        if (await inboxGuard.AlreadyProcessedAsync(request.MessageId, Source, cancellationToken))
        {
            // Already applied: report the existing record rather than failing, so the sender can stop
            // retrying.
            var existing = await dbContext.PatientConsumptions.AsNoTracking()
                .Where(c => c.CorrelationId == request.MessageId)
                .Select(c => c.Id)
                .FirstOrDefaultAsync(cancellationToken);

            return Result.Success(existing);
        }

        var input = request.Consumption with { CorrelationId = request.Consumption.CorrelationId ?? request.MessageId };

        var result = await ConsumptionPosting.RecordAsync(
            unitOfWork, dbContext, concurrencyLock, input, request.Source,
            DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime), cancellationToken);

        if (result.IsFailure)
            return result;

        await inboxGuard.MarkProcessedAsync(
            request.MessageId, Source, nameof(RecordPatientConsumptionCommand), cancellationToken: cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return result;
    }
}

// ---- Inbound: Pharmacy ----------------------------------------------------------------------------

public sealed record RecordPharmacyDispenseConsumptionCommand(
    string MessageId,
    RecordConsumptionInput Consumption)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:integration:consume";

    public string EntityName => "PatientConsumption";
}

/// <summary>
/// Records a pharmacy dispense (spec §13.2). Same ledger effect as the EMR path, with one extra
/// gate: the batch is checked before anything is deducted. A dispense of recalled or expired stock
/// must fail loudly rather than post and be discovered later, because by then the medication has
/// reached a patient.
/// </summary>
public sealed class RecordPharmacyDispenseConsumptionCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IInventoryConcurrencyLock concurrencyLock,
    IDateTimeProvider dateTimeProvider,
    IInboxGuard inboxGuard)
    : IRequestHandler<RecordPharmacyDispenseConsumptionCommand, Result<Guid>>
{
    private const string Source = "pharmacy";

    public async Task<Result<Guid>> Handle(
        RecordPharmacyDispenseConsumptionCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.MessageId))
            return Result.Failure<Guid>(Error.Validation("PatientConsumption.MissingMessageId", "An inbound message needs an id for idempotency."));

        if (await inboxGuard.AlreadyProcessedAsync(request.MessageId, Source, cancellationToken))
        {
            var existing = await dbContext.PatientConsumptions.AsNoTracking()
                .Where(c => c.CorrelationId == request.MessageId)
                .Select(c => c.Id)
                .FirstOrDefaultAsync(cancellationToken);

            return Result.Success(existing);
        }

        // Controlled-batch check before any deduction (spec §13.2).
        if (request.Consumption.StockLotId is { } lotId)
        {
            var lot = await dbContext.StockLots.AsNoTracking()
                .Where(l => l.Id == lotId)
                .Select(l => new { l.LotNumber, l.ExpiryDate, l.IsRecallBlocked })
                .FirstOrDefaultAsync(cancellationToken);

            if (lot is null)
                return Result.Failure<Guid>(Error.Validation("PatientConsumption.UnknownLot", "The specified lot does not exist."));

            if (lot.IsRecallBlocked)
            {
                return Result.Failure<Guid>(Error.Conflict(
                    "PatientConsumption.LotRecallBlocked",
                    $"Lot {lot.LotNumber} is blocked by a recall and must not be dispensed."));
            }

            var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime);

            if (lot.ExpiryDate is { } expiry && expiry <= today)
            {
                return Result.Failure<Guid>(Error.Conflict(
                    "PatientConsumption.LotExpired",
                    $"Lot {lot.LotNumber} expired on {expiry:yyyy-MM-dd} and must not be dispensed."));
            }
        }

        var input = request.Consumption with { CorrelationId = request.Consumption.CorrelationId ?? request.MessageId };

        var result = await ConsumptionPosting.RecordAsync(
            unitOfWork, dbContext, concurrencyLock, input, ConsumptionSource.Pharmacy,
            DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime), cancellationToken);

        if (result.IsFailure)
            return result;

        await inboxGuard.MarkProcessedAsync(
            request.MessageId, Source, nameof(RecordPharmacyDispenseConsumptionCommand), cancellationToken: cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return result;
    }
}

// ---- Reverse ---------------------------------------------------------------------------------------

public sealed record ReversePatientConsumptionCommand(
    Guid PatientConsumptionId,
    string Reason,
    bool ReturnToStock,
    string? MessageId = null) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:integration:consume";

    public string EntityName => "PatientConsumption";

    public string? EntityId => PatientConsumptionId.ToString();

    public Guid DocumentId => PatientConsumptionId;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.PatientConsumption;
}

/// <summary>
/// Undoes a consumption (spec §12.2). The caller states whether the stock physically comes back:
/// an unopened box returns to the shelf, an opened vial does not, and the system cannot tell which
/// from the record alone. Only when it does come back is a return leg posted — reversing the
/// paperwork while silently re-creating stock that was thrown away would corrupt the balance.
/// </summary>
public sealed class ReversePatientConsumptionCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    IInventoryConcurrencyLock concurrencyLock,
    IInboxGuard inboxGuard)
    : IRequestHandler<ReversePatientConsumptionCommand, Result>
{
    private const string Source = "clinical";

    public async Task<Result> Handle(ReversePatientConsumptionCommand request, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(request.MessageId)
            && await inboxGuard.AlreadyProcessedAsync(request.MessageId, Source, cancellationToken))
        {
            return Result.Success();
        }

        var consumption = await dbContext.PatientConsumptions
            .FirstOrDefaultAsync(c => c.Id == request.PatientConsumptionId, cancellationToken);

        if (consumption is null)
            return Result.Failure(Error.NotFound("PatientConsumption.NotFound", $"Consumption '{request.PatientConsumptionId}' was not found."));

        try
        {
            consumption.Reverse(request.Reason, dateTimeProvider.UtcNow, request.ReturnToStock);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("PatientConsumption.InvalidReversal", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("PatientConsumption.AlreadyReversed", ex.Message));
        }

        unitOfWork.Repository<PatientConsumptionEntity>().Update(consumption);

        if (request.ReturnToStock)
        {
            await concurrencyLock.AcquireAsync(consumption.ItemId, consumption.SourceWarehouseId, cancellationToken);

            var returnLeg = InventoryTransaction.Create(
                InventoryTransactionType.ReturnIn,
                consumption.ItemId,
                consumption.SourceWarehouseId,
                consumption.Quantity,
                reasonCode: "PATIENT_CONSUMPTION_REVERSAL",
                lotNumber: consumption.LotNumber,
                stockLotId: consumption.StockLotId,
                stockSerialId: consumption.StockSerialId,
                stockStatus: StockStatus.Available);

            await unitOfWork.Repository<InventoryTransaction>().AddAsync(returnLeg, cancellationToken);
            await StockBalanceProjector.ApplyAsync(dbContext, returnLeg, cancellationToken);
            await InventoryCostProjector.ApplyAsync(dbContext, returnLeg, cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(request.MessageId))
        {
            await inboxGuard.MarkProcessedAsync(
                request.MessageId, Source, nameof(ReversePatientConsumptionCommand), cancellationToken: cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Query ------------------------------------------------------------------------------------------

public sealed record ListPatientConsumptionQuery(
    Guid? PatientId = null,
    Guid? ProcedureId = null,
    Guid? ItemId = null,
    Guid? StockLotId = null,
    Guid? AfterId = null,
    int PageSize = 20) : IQuery<Result<CursorPagedResult<PatientConsumptionDto>>>, IRequirePermission, IKeysetPagedQuery, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:patient-consumption:read";

    public object WithPage(Guid? afterId, int pageSize) => this with { AfterId = afterId, PageSize = pageSize };

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

/// <summary>
/// The consumption report (spec §12.2). Permission-gated separately from the rest of inventory
/// because these rows carry patient identifiers, and seeing what a warehouse issued is a different
/// authorization question from seeing which patient received it (spec §41).
/// </summary>
public sealed class ListPatientConsumptionQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPatientConsumptionQuery, Result<CursorPagedResult<PatientConsumptionDto>>>
{
    public async Task<Result<CursorPagedResult<PatientConsumptionDto>>> Handle(
        ListPatientConsumptionQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PatientConsumptions.AsNoTracking();
        query = query.InFacility(dbContext, request.FacilityId, c => c.SourceWarehouseId);

        if (request.PatientId is { } patientId)
            query = query.Where(c => c.PatientId == patientId);

        if (request.ProcedureId is { } procedureId)
            query = query.Where(c => c.ProcedureId == procedureId);

        if (request.ItemId is { } itemId)
            query = query.Where(c => c.ItemId == itemId);

        if (request.StockLotId is { } stockLotId)
            query = query.Where(c => c.StockLotId == stockLotId);

        // Counted over the filters but before the cursor narrows the query: the cursor means
        // "rows after this one", so counting with it applied would report a smaller total on
        // every page rather than the size of the filtered set.
        var totalCount = await query.CountAsync(cancellationToken);

        if (request.AfterId is { } afterId)
            query = query.Where(c => c.Id.CompareTo(afterId) < 0);

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var rows = await query
            .OrderByDescending(c => c.Id)
            .Take(pageSize + 1)
            .Select(c => new
            {
                c.Id,
                c.ItemId,
                c.StockLotId,
                c.LotNumber,
                c.StockSerialId,
                c.Quantity,
                c.SourceWarehouseId,
                c.ConsumedAt,
                c.Source,
                c.Status,
                c.PatientId,
                c.EncounterId,
                c.ProcedureId,
                c.DepartmentId,
                c.CostCenterReference,
                c.ReversalReason,
                c.ReversedAt,
            })
            .ToListAsync(cancellationToken);

        var hasMore = rows.Count > pageSize;
        var pageRows = hasMore ? rows.Take(pageSize).ToList() : rows;

        var itemIds = pageRows.Select(r => r.ItemId).Distinct().ToList();

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var warehouseIds = pageRows.Select(r => r.SourceWarehouseId).Distinct().ToList();

        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .Select(w => new { w.Id, w.Name, w.ArabicName })
            .ToDictionaryAsync(w => w.Id, cancellationToken);

        var dtos = pageRows
            .Select(r => new PatientConsumptionDto(
                r.Id, r.ItemId, items[r.ItemId].Code, items[r.ItemId].Name, items[r.ItemId].ArabicName,
                r.StockLotId, r.LotNumber, r.StockSerialId, r.Quantity,
                r.SourceWarehouseId, warehouses[r.SourceWarehouseId].Name, warehouses[r.SourceWarehouseId].ArabicName,
                r.ConsumedAt, r.Source, r.Status, r.PatientId, r.EncounterId, r.ProcedureId, r.DepartmentId,
                r.CostCenterReference, r.ReversalReason, r.ReversedAt))
            .ToList();

        var nextCursor = hasMore ? dtos[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<PatientConsumptionDto>(dtos, nextCursor, totalCount));
    }
}
