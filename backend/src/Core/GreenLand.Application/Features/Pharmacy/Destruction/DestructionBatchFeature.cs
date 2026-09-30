using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Destruction;

// ---- Waste and destruction beyond controlled drugs (spec §28; HIS-124) ---------------------------
//
// HIS-090 made controlled destruction fully auditable. Everything else -- expired stock, damage, a
// fridge that failed overnight -- left the shelf with nothing but an adjustment behind it. This is
// the same trail for the rest: a batch, a coded reason per line, signatures where policy demands
// them, the Inventory write-off, and a certificate that is a real document.
//
// The write-off goes through IInventoryStockGateway.DisposeAsync, added by this task. Inventory
// still owns the ledger and keeps its own DisposalRequest row, so a destruction raised here and one
// raised from the store look identical in Inventory's reports.

/// <summary>Whether a destruction needs a second pair of eyes (spec §28; HIS-124).</summary>
public static class DestructionWitnessPolicy
{
    /// <summary>
    /// Above this value a witness is required whatever else is true. A trolley of expired
    /// paracetamol and a pallet of insulin are not the same event, and the second one is worth
    /// somebody watching.
    /// </summary>
    public const decimal DefaultWitnessValueThreshold = 500m;

    /// <summary>
    /// Whether policy requires a witness for this batch.
    ///
    /// <para>
    /// Always for a hazardous or high-alert medicine, and above a value threshold for anything else.
    /// The point of a threshold rather than "always" is that a rule which makes a pharmacist find a
    /// colleague for four expired paracetamol is one people work around, and a witness rule people
    /// work around protects nothing.
    /// </para>
    /// </summary>
    public static bool IsWitnessRequired(bool anyHighAlert, bool anyHazardous, decimal estimatedValue, decimal threshold) =>
        anyHighAlert || anyHazardous || estimatedValue >= threshold;
}

// ---- DTOs -------------------------------------------------------------------------------------------

public sealed record DestructionBatchLineDto(
    Guid Id,
    Guid MedicationProductId,
    string ProductName,
    Guid InventoryItemId,
    Guid WarehouseId,
    Guid? StockLotId,
    string? LotNumber,
    DateOnly? ExpiryDate,
    decimal Quantity,
    DisposalReason Reason,
    Guid? ReasonItemId,
    string? ReasonName,
    Guid? InventoryTransactionId,
    Guid? DisposalRequestId);

public sealed record DestructionBatchDto(
    Guid Id,
    string Number,
    Guid PharmacyLocationId,
    string LocationName,
    DestructionBatchStatus Status,
    DisposalMethod Method,
    DateTimeOffset CreatedOn,
    Guid CreatedByUserId,
    string CreatedByName,
    DateTimeOffset? AuthorisedAt,
    Guid? AuthorisedByUserId,
    string? AuthorisedByName,
    Guid? WitnessUserId,
    string? WitnessName,
    DateTimeOffset? DestroyedAt,
    Guid? DestroyedByUserId,
    string? DestroyedByName,
    Guid? CertificateAttachmentId,
    string? CertificateReference,
    decimal TotalQuantity,
    int LineCount,
    string? Notes,
    IReadOnlyList<DestructionBatchLineDto> Lines);

/// <summary>One row of the waste report (spec §28, §46.3).</summary>
public sealed record WasteReportRowDto(
    DisposalReason Reason,
    int BatchCount,
    int LineCount,
    decimal Quantity,
    int ProductCount);

/// <summary>
/// What was destroyed over a period, and why (spec §28).
///
/// <para>
/// <b>Controlled and non-controlled are counted separately and both are shown.</b> They are
/// destroyed under different rules and reported to different people, and a single total would be
/// useless to both.
/// </para>
/// </summary>
public sealed record WasteReportDto(
    DateOnly FromDate,
    DateOnly ToDate,
    decimal TotalQuantityDestroyed,
    int BatchesDestroyed,
    int ControlledDestructions,
    decimal ControlledQuantityDestroyed,
    IReadOnlyList<WasteReportRowDto> ByReason);

// ---- Commands ---------------------------------------------------------------------------------------

public sealed record OpenDestructionBatchCommand(
    Guid PharmacyLocationId,
    DisposalMethod Method = DisposalMethod.Incineration,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:destruction:write";

    public string EntityName => "DestructionBatch";

    public string? EntityId => null;

    public string? Summary => $"Destruction batch opened at {PharmacyLocationId}";
}

public sealed class OpenDestructionBatchCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser,
    IDateTimeProvider clock, IDocumentNumberGenerator numbers)
    : IRequestHandler<OpenDestructionBatchCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(OpenDestructionBatchCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        if (!await dbContext.PharmacyLocations.AsNoTracking()
                .AnyAsync(l => l.Id == request.PharmacyLocationId && l.IsActive, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation(
                "Destruction.InvalidLocation", "The selected pharmacy location is not active."));
        }

        var number = await numbers.GenerateAsync("DESTRUCTION", cancellationToken);

        var batch = DestructionBatch.Open(
            number, request.PharmacyLocationId, request.Method, clock.UtcNow, userId, request.Notes);

        dbContext.DestructionBatches.Add(batch);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(batch.Id);
    }
}

public sealed record AddDestructionLineCommand(
    Guid BatchId,
    Guid MedicationProductId,
    decimal Quantity,
    DisposalReason Reason,
    Guid? StockLotId = null,
    Guid? ReasonItemId = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:destruction:write";

    public string EntityName => "DestructionBatch";

    public string? EntityId => BatchId.ToString();
}

public sealed class AddDestructionLineCommandValidator : AbstractValidator<AddDestructionLineCommand>
{
    public AddDestructionLineCommandValidator()
    {
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.Reason).IsInEnum();
    }
}

public sealed class AddDestructionLineCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<AddDestructionLineCommand, Result<Guid>>
{
    /// <summary>
    /// Appending a child row does not make EF write the parent, so the parent's <c>RowVersion</c> never
    /// rotates and there is nothing for the optimistic token to compare (HIS-128 pinned this; HIS-159
    /// closes it). The aggregate's own status check runs against <b>the state this writer loaded</b>,
    /// not the state on disk, so a writer holding an open parent could append to one somebody else had
    /// already closed.
    ///
    /// <para>
    /// <b>Why this is a conditional touch and not a token rotation.</b> Marking the parent modified would
    /// rotate its token on every insert — and then two runners appending two <em>different</em> lines
    /// would conflict, which is the wrong answer: those are two legitimate lines, not a lost edit. This
    /// instead issues one <c>UPDATE</c> against the parent <b>predicated on the state that makes the
    /// append legal</b>. Two appenders both match and both succeed; an appender whose parent has moved on
    /// matches nothing and is refused. It is the difference between "has anyone touched this row" and
    /// "is this row still something I may append to", and only the second is the question being asked.
    /// </para>
    /// </summary>
    private const string StillAppendable = "the parent must still be Draft when the line lands";


    public async Task<Result<Guid>> Handle(AddDestructionLineCommand request, CancellationToken cancellationToken)
    {
        var batch = await dbContext.DestructionBatches
            .Include(b => b.Lines)
            .FirstOrDefaultAsync(b => b.Id == request.BatchId, cancellationToken);

        if (batch is null)
            return Result.Failure<Guid>(Error.NotFound("Destruction.NotFound", "That batch no longer exists."));

        var product = await dbContext.MedicationProducts.AsNoTracking()
            .Where(p => p.Id == request.MedicationProductId)
            .Select(p => new { p.Id, p.InventoryItemId, p.MedicationConceptId })
            .FirstOrDefaultAsync(cancellationToken);

        if (product is null)
            return Result.Failure<Guid>(Error.NotFound("MedicationProduct.NotFound", "That product does not exist."));

        // Controlled stock has its own chain (HIS-090) with a collection witness, a destruction
        // store and a register entry. Letting it through here would give it a second, weaker path.
        var isControlled = await dbContext.MedicationConcepts.AsNoTracking()
            .AnyAsync(c => c.Id == product.MedicationConceptId && c.IsControlled, cancellationToken);

        if (isControlled)
        {
            return Result.Failure<Guid>(Error.Validation(
                "Destruction.ControlledNotAllowed",
                "A controlled medication is destroyed through the controlled-drug chain, which records a collection witness and a register entry."));
        }

        var warehouseId = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.Id == batch.PharmacyLocationId)
            .Select(l => l.WarehouseId)
            .FirstOrDefaultAsync(cancellationToken);

        if (warehouseId == Guid.Empty)
            return Result.Failure<Guid>(Error.Validation("Destruction.InvalidLocation", "That batch's location has no store."));

        var lot = request.StockLotId is { } lotId
            ? await dbContext.StockLots.AsNoTracking()
                .Where(l => l.Id == lotId)
                .Select(l => new { l.LotNumber, l.ExpiryDate })
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        DestructionBatchLine line;

        try
        {
            line = batch.AddLine(
                product.Id, product.InventoryItemId, warehouseId, request.Quantity, request.Reason,
                request.StockLotId, lot?.LotNumber, lot?.ExpiryDate, request.ReasonItemId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Destruction.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("Destruction.WrongStatus", ex.Message));
        }

        // Added to its own set outright: a child handed to a tracked parent is inferred Modified,
        // and the insert becomes an UPDATE of a row that was never written (HIS-104).
        dbContext.DestructionBatchLines.Add(line);

        return await unitOfWork.ExecuteInTransactionAsync(
            async token =>
            {
                // The parent is touched here, conditionally on still being Draft -- see the note at the
                // top of this handler for why this is not a plain token rotation.
                var stillDraft = await dbContext.DestructionBatches
                    .Where(b => b.Id == request.BatchId && b.Status == DestructionBatchStatus.Draft)
                    .ExecuteUpdateAsync(b => b.SetProperty(x => x.UpdatedAt, DateTimeOffset.UtcNow), token);

                if (stillDraft == 0)
                {
                    return Result.Failure<Guid>(Error.Conflict(
                        "Destruction.WrongStatus",
                        "That destruction batch was authorised or posted by someone else while this line was being added."));
                }

                await unitOfWork.SaveChangesAsync(token);

                return Result.Success(line.Id);
            },
            cancellationToken);
    }
}

public sealed record AuthoriseDestructionBatchCommand(Guid BatchId, Guid? WitnessUserId = null)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:destruction:authorise";

    public string EntityName => "DestructionBatch";

    public string? EntityId => BatchId.ToString();

    public string? Summary => $"Destruction batch {BatchId} authorised";
}

public sealed class AuthoriseDestructionBatchCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<AuthoriseDestructionBatchCommand, Result>
{
    public async Task<Result> Handle(AuthoriseDestructionBatchCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var batch = await dbContext.DestructionBatches
            .Include(b => b.Lines)
            .FirstOrDefaultAsync(b => b.Id == request.BatchId, cancellationToken);

        if (batch is null)
            return Result.Failure(Error.NotFound("Destruction.NotFound", "That batch no longer exists."));

        var witnessRequired = await IsWitnessRequiredAsync(dbContext, batch, cancellationToken);

        try
        {
            batch.Authorise(clock.UtcNow, userId, request.WitnessUserId, witnessRequired);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("Destruction.WitnessRequired", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Destruction.WrongStatus", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    internal static async Task<bool> IsWitnessRequiredAsync(
        IApplicationDbContext dbContext, DestructionBatch batch, CancellationToken cancellationToken)
    {
        var productIds = batch.Lines.Select(l => l.MedicationProductId).Distinct().ToList();

        if (productIds.Count == 0)
            return false;

        var conceptIds = await dbContext.MedicationProducts.AsNoTracking()
            .Where(p => productIds.Contains(p.Id))
            .Select(p => p.MedicationConceptId)
            .ToListAsync(cancellationToken);

        var flags = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => conceptIds.Contains(c.Id))
            .Select(c => new { c.IsHighAlert, c.IsHazardous })
            .ToListAsync(cancellationToken);

        // Value is the item's last known cost, which is the figure Inventory would use. Absent a
        // cost the line contributes nothing rather than blocking: an unpriced item should not make
        // a witness mandatory by accident.
        var itemIds = batch.Lines.Select(l => l.InventoryItemId).Distinct().ToList();

        var costs = await dbContext.ItemCostStates.AsNoTracking()
            .Where(c => itemIds.Contains(c.ItemId))
            .Select(c => new { c.ItemId, c.AverageUnitCost })
            .ToListAsync(cancellationToken);

        var value = batch.Lines.Sum(line =>
            line.Quantity * (costs.Find(c => c.ItemId == line.InventoryItemId)?.AverageUnitCost ?? 0m));

        return DestructionWitnessPolicy.IsWitnessRequired(
            flags.Exists(f => f.IsHighAlert),
            flags.Exists(f => f.IsHazardous),
            value,
            DestructionWitnessPolicy.DefaultWitnessValueThreshold);
    }
}

/// <summary>
/// Destroys the batch: posts every line's write-off and closes the record (spec §28; HIS-124).
///
/// <para>
/// <b>This is where the stock actually leaves</b>, and a disposal has no reversing entry — so each
/// line's key is stable and the gateway is idempotent on it, meaning a retried call finds the
/// movement already posted rather than destroying twice.
/// </para>
/// </summary>
public sealed record DestroyBatchCommand(Guid BatchId)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:destruction:authorise";

    public string EntityName => "DestructionBatch";

    public string? EntityId => BatchId.ToString();

    public string? Summary => $"Destruction batch {BatchId} carried out";
}

public sealed class DestroyBatchCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser,
    IDateTimeProvider clock, IInventoryStockGateway stockGateway)
    : IRequestHandler<DestroyBatchCommand, Result>
{
    public async Task<Result> Handle(DestroyBatchCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var batch = await dbContext.DestructionBatches
            .Include(b => b.Lines)
            .FirstOrDefaultAsync(b => b.Id == request.BatchId, cancellationToken);

        if (batch is null)
            return Result.Failure(Error.NotFound("Destruction.NotFound", "That batch no longer exists."));

        if (batch.Status is not DestructionBatchStatus.Authorised)
        {
            return Result.Failure(Error.Conflict(
                "Destruction.NotAuthorised", $"A '{batch.Status}' batch cannot be destroyed."));
        }

        var itemIds = batch.Lines.Select(l => l.InventoryItemId).Distinct().ToList();

        var uoms = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.BaseUomId, cancellationToken);

        var warehouseLocationId = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.Id == batch.PharmacyLocationId)
            .Select(l => l.WarehouseLocationId)
            .FirstOrDefaultAsync(cancellationToken);

        foreach (var line in batch.Lines)
        {
            if (line.InventoryTransactionId is not null)
                continue;

            if (!uoms.TryGetValue(line.InventoryItemId, out var uomId))
            {
                return Result.Failure(Error.NotFound(
                    "Destruction.ItemUnresolvable", "An inventory item on this batch no longer exists."));
            }

            var disposal = await stockGateway.DisposeAsync(
                new StockDisposalRequest(
                    line.InventoryItemId,
                    line.WarehouseId,
                    line.Quantity,
                    uomId,
                    line.Reason,
                    batch.Method,
                    $"Pharmacy destruction batch {batch.Number}",
                    line.SourceKey,
                    // Destroyed straight out of Available: unlike a controlled drug, ordinary
                    // expired stock is not collected into a destruction store first, so quarantining
                    // it only to destroy it in the same breath would be ceremony.
                    SourceStockStatus: StockStatus.Available,
                    StockLotId: line.StockLotId,
                    LotNumber: line.LotNumber,
                    LocationId: warehouseLocationId,
                    DisposedByUserId: userId,
                    WitnessedByUserId: batch.WitnessUserId,
                    CertificateReference: batch.CertificateReference,
                    ReferenceNumber: batch.Number),
                cancellationToken);

            if (disposal.IsFailure)
                return Result.Failure(disposal.FirstError);

            line.RecordDisposal(disposal.Value.TransactionId, disposal.Value.DisposalRequestId);
        }

        try
        {
            batch.MarkDestroyed(clock.UtcNow, userId);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Destruction.WrongStatus", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed record AttachDestructionCertificateCommand(Guid BatchId, Guid AttachmentId)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:destruction:write";

    public string EntityName => "DestructionBatch";

    public string? EntityId => BatchId.ToString();
}

public sealed class AttachDestructionCertificateCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<AttachDestructionCertificateCommand, Result>
{
    public async Task<Result> Handle(AttachDestructionCertificateCommand request, CancellationToken cancellationToken)
    {
        var batch = await dbContext.DestructionBatches.FirstOrDefaultAsync(b => b.Id == request.BatchId, cancellationToken);

        if (batch is null)
            return Result.Failure(Error.NotFound("Destruction.NotFound", "That batch no longer exists."));

        var attachment = await dbContext.PharmacyAttachments.AsNoTracking()
            .Where(a => a.Id == request.AttachmentId)
            .Select(a => new { a.Classification })
            .FirstOrDefaultAsync(cancellationToken);

        if (attachment is null)
            return Result.Failure(Error.NotFound("PharmacyAttachment.NotFound", "That document no longer exists."));

        if (attachment.Classification is not PharmacyAttachmentClassification.WasteDestructionCertificate)
        {
            return Result.Failure(Error.Validation(
                "Destruction.WrongClassification",
                "A destruction certificate is classified as one. The classification decides who may see it."));
        }

        try
        {
            batch.AttachCertificate(request.AttachmentId);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Destruction.WrongStatus", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Reading ----------------------------------------------------------------------------------------

public sealed record DestructionBatchesQuery(
    Guid? PharmacyLocationId = null, DestructionBatchStatus? Status = null, int Limit = 100)
    : IQuery<Result<IReadOnlyList<DestructionBatchDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:destruction:read";
}

public sealed class DestructionBatchesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<DestructionBatchesQuery, Result<IReadOnlyList<DestructionBatchDto>>>
{
    public async Task<Result<IReadOnlyList<DestructionBatchDto>>> Handle(
        DestructionBatchesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.DestructionBatches.AsNoTracking().Include(b => b.Lines).AsQueryable();

        if (request.PharmacyLocationId is { } locationId)
            query = query.Where(b => b.PharmacyLocationId == locationId);

        if (request.Status is { } status)
            query = query.Where(b => b.Status == status);

        var batches = await query.ToListAsync(cancellationToken);

        if (batches.Count == 0)
            return Result.Success<IReadOnlyList<DestructionBatchDto>>([]);

        var locationIds = batches.Select(b => b.PharmacyLocationId).Distinct().ToList();

        var locations = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => locationIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, l => l.NameEn, cancellationToken);

        var userIds = batches.Select(b => b.CreatedByUserId)
            .Concat(batches.Select(b => b.AuthorisedByUserId).OfType<Guid>())
            .Concat(batches.Select(b => b.WitnessUserId).OfType<Guid>())
            .Concat(batches.Select(b => b.DestroyedByUserId).OfType<Guid>())
            .Distinct()
            .ToList();

        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => $"{u.Name.FirstName} {u.Name.LastName}".Trim(), cancellationToken);

        var productIds = batches.SelectMany(b => b.Lines).Select(l => l.MedicationProductId).Distinct().ToList();

        var products = await dbContext.MedicationProducts.AsNoTracking()
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.BrandNameEn, cancellationToken);

        var reasonIds = batches.SelectMany(b => b.Lines).Select(l => l.ReasonItemId).OfType<Guid>().Distinct().ToList();

        var reasons = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .Where(i => reasonIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.NameEn, cancellationToken);

        // Materialised before ordering: SQLite cannot order by a DateTimeOffset.
        var dtos = batches
            .OrderByDescending(b => b.CreatedOn)
            .Take(Math.Clamp(request.Limit, 1, 500))
            .Select(b => new DestructionBatchDto(
                b.Id,
                b.Number,
                b.PharmacyLocationId,
                locations.GetValueOrDefault(b.PharmacyLocationId) ?? string.Empty,
                b.Status,
                b.Method,
                b.CreatedOn,
                b.CreatedByUserId,
                users.GetValueOrDefault(b.CreatedByUserId) ?? string.Empty,
                b.AuthorisedAt,
                b.AuthorisedByUserId,
                b.AuthorisedByUserId is { } authorised ? users.GetValueOrDefault(authorised) : null,
                b.WitnessUserId,
                b.WitnessUserId is { } witness ? users.GetValueOrDefault(witness) : null,
                b.DestroyedAt,
                b.DestroyedByUserId,
                b.DestroyedByUserId is { } destroyed ? users.GetValueOrDefault(destroyed) : null,
                b.CertificateAttachmentId,
                b.CertificateReference,
                b.TotalQuantity,
                b.LineCount,
                b.Notes,
                b.Lines
                    .Select(l => new DestructionBatchLineDto(
                        l.Id,
                        l.MedicationProductId,
                        products.GetValueOrDefault(l.MedicationProductId) ?? string.Empty,
                        l.InventoryItemId,
                        l.WarehouseId,
                        l.StockLotId,
                        l.LotNumber,
                        l.ExpiryDate,
                        l.Quantity,
                        l.Reason,
                        l.ReasonItemId,
                        l.ReasonItemId is { } reasonId ? reasons.GetValueOrDefault(reasonId) : null,
                        l.InventoryTransactionId,
                        l.DisposalRequestId))
                    .ToList()))
            .ToList();

        return Result.Success<IReadOnlyList<DestructionBatchDto>>(dtos);
    }
}

/// <summary>
/// What was destroyed over a period and why (spec §28).
///
/// <para>
/// Reads the batches rather than the ledger: the ledger says a quantity left, the batch says which
/// coded reason it left for, and §28 asks for the reason. Controlled destructions are counted
/// beside them from their own chain, never folded in.
/// </para>
/// </summary>
public sealed record WasteReportQuery(DateOnly? FromDate = null, DateOnly? ToDate = null, Guid? PharmacyLocationId = null)
    : IQuery<Result<WasteReportDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:destruction:read";
}

public sealed class WasteReportQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<WasteReportQuery, Result<WasteReportDto>>
{
    public async Task<Result<WasteReportDto>> Handle(WasteReportQuery request, CancellationToken cancellationToken)
    {
        var to = request.ToDate ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var from = request.FromDate ?? to.AddDays(-30);

        if (to < from)
        {
            return Result.Failure<WasteReportDto>(Error.Validation(
                "Waste.BadPeriod", "The end of the period cannot precede its start."));
        }

        var window = new Analytics.DateWindow(from, to);

        var batches = await dbContext.DestructionBatches.AsNoTracking()
            .Include(b => b.Lines)
            .Where(b => b.Status == DestructionBatchStatus.Destroyed)
            .Where(b => request.PharmacyLocationId == null || b.PharmacyLocationId == request.PharmacyLocationId)
            .ToListAsync(cancellationToken);

        // Materialised before the window test: SQLite cannot compare a DateTimeOffset.
        var destroyed = batches
            .Where(b => b.DestroyedAt is { } destroyedAt && window.Contains(destroyedAt))
            .ToList();

        var lines = destroyed.SelectMany(b => b.Lines.Select(l => (Batch: b, Line: l))).ToList();

        var byReason = lines
            .GroupBy(x => x.Line.Reason)
            .Select(g => new WasteReportRowDto(
                g.Key,
                g.Select(x => x.Batch.Id).Distinct().Count(),
                g.Count(),
                g.Sum(x => x.Line.Quantity),
                g.Select(x => x.Line.MedicationProductId).Distinct().Count()))
            .OrderByDescending(r => r.Quantity)
            .ToList();

        // The controlled half, from its own chain (HIS-090). Counted beside, never folded in: the
        // two are destroyed under different rules and reported to different people.
        var controlled = await dbContext.ControlledDestructions.AsNoTracking()
            .Where(d => d.Status == ControlledDestructionStatus.Destroyed)
            .Where(d => request.PharmacyLocationId == null || d.PharmacyLocationId == request.PharmacyLocationId)
            .Select(d => new { d.DestroyedAt, d.Quantity })
            .ToListAsync(cancellationToken);

        var controlledInWindow = controlled
            .Where(d => d.DestroyedAt is { } destroyedAt && window.Contains(destroyedAt))
            .ToList();

        return Result.Success(new WasteReportDto(
            from,
            to,
            lines.Sum(x => x.Line.Quantity),
            destroyed.Count,
            controlledInWindow.Count,
            controlledInWindow.Sum(d => d.Quantity),
            byReason));
    }
}
