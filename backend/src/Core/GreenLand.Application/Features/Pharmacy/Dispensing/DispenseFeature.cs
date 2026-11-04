using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Application.Features.Pharmacy.Credentials;
using GreenLand.Application.Features.Pharmacy.HighAlert;
using GreenLand.Application.Features.Pharmacy.Outpatient;
using GreenLand.Application.Features.Pharmacy.Substitution;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Dispensing;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record DispenseLineDto(
    Guid Id,
    Guid MedicationConceptId,
    string MedicationName,
    Guid MedicationProductId,
    string ProductBrandName,
    Guid InventoryItemId,
    decimal Quantity,
    Guid? QuantityUnitOfMeasureId,
    decimal? StockQuantity,
    Guid? StockLotId,
    string? LotNumber,
    DateOnly? ExpiryDate,
    Guid? InventoryTransactionId,
    bool IsLotOverride,
    Guid? SubstitutedForMedicationConceptId,
    MedicationAlternativeType? SubstitutionType,
    Guid? SubstitutionReasonItemId,
    bool IsSubstitution);

public sealed record DispenseDto(
    Guid Id,
    string Number,
    Guid PharmacyOrderId,
    Guid PatientId,
    string PatientName,
    string? PatientMrn,
    Guid PharmacyLocationId,
    string PharmacyLocationName,
    DispenseStatus Status,
    Guid DispensedByUserId,
    string DispensedByName,
    Guid? CheckedByUserId,
    string? CheckedByName,
    DateTimeOffset? FinalizedAt,
    string? Notes,
    string? StockCommitError,
    int StockIssueAttemptCount,
    DateTimeOffset? LastStockIssueAttemptAt,
    Guid? ReversalOfDispenseId,
    DateTimeOffset? ReversedAt,
    Guid? ReversedByUserId,
    string? ReversedByName,
    Guid? ReversalWitnessUserId,
    string? ReversalWitnessName,
    string? ReversalReason,
    DateTimeOffset? DeliveredAt,
    Guid? ReceivedByUserId,
    string? ReceivedByName,
    IReadOnlyList<DispenseLineDto> Lines);

/// <summary>A lot the pharmacy may draw from, with the FEFO suggestion already applied by Inventory.</summary>
/// <summary>
/// <see cref="AvailableQuantity"/> is in the Inventory item's stock unit, as the ledger holds it;
/// <see cref="AvailableDispensingUnits"/> is the same stock counted the way the pharmacist will
/// dispense it (HIS-071) -- 3 boxes of 10 shows as 30 tablets.
/// </summary>
public sealed record DispensableLotDto(
    Guid StockLotId,
    string LotNumber,
    DateOnly? ExpiryDate,
    decimal AvailableQuantity,
    bool IsFefoSuggestion,
    decimal AvailableDispensingUnits,
    Guid StockUnitOfMeasureId,
    Guid DispensingUnitOfMeasureId);

// ---- Stock availability ----------------------------------------------------------------------

/// <summary>
/// What can actually be dispensed for a product at a pharmacy location (spec §9, §10). Reads
/// Inventory through the stock gateway -- pharmacy holds no balance of its own, so this is always a
/// live answer rather than a cached one.
/// </summary>
public sealed record GetDispensableLotsQuery(Guid MedicationProductId, Guid PharmacyLocationId)
    : IQuery<Result<IReadOnlyList<DispensableLotDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:dispensing:read";
}

public sealed class GetDispensableLotsQueryHandler(
    IApplicationDbContext dbContext, IInventoryStockGateway stockGateway, IDateTimeProvider clock,
    IPharmacyUnitConversionService unitConversions)
    : IRequestHandler<GetDispensableLotsQuery, Result<IReadOnlyList<DispensableLotDto>>>
{
    public async Task<Result<IReadOnlyList<DispensableLotDto>>> Handle(
        GetDispensableLotsQuery request, CancellationToken cancellationToken)
    {
        var product = await dbContext.MedicationProducts.AsNoTracking()
            .Where(p => p.Id == request.MedicationProductId)
            .Select(p => new { p.InventoryItemId })
            .FirstOrDefaultAsync(cancellationToken);

        if (product is null)
            return Result.Failure<IReadOnlyList<DispensableLotDto>>(Error.NotFound("MedicationProduct.NotFound", "The requested product does not exist."));

        var warehouseId = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.Id == request.PharmacyLocationId)
            .Select(l => (Guid?)l.WarehouseId)
            .FirstOrDefaultAsync(cancellationToken);

        if (warehouseId is null)
            return Result.Failure<IReadOnlyList<DispensableLotDto>>(Error.NotFound("PharmacyLocation.NotFound", "The requested pharmacy location does not exist."));

        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var lots = await stockGateway.GetEligibleLotsAsync(product.InventoryItemId, warehouseId.Value, today, cancellationToken);

        var profile = await unitConversions.GetProfileAsync(request.MedicationProductId, cancellationToken);
        if (profile.IsFailure)
            return Result.Failure<IReadOnlyList<DispensableLotDto>>(profile.FirstError);

        var units = profile.Value;
        var items = new List<DispensableLotDto>(lots.Count);

        foreach (var (lot, index) in lots.Select((lot, index) => (lot, index)))
        {
            var dispensing = unitConversions.Convert(units, lot.AvailableQuantity, units.StockUnitOfMeasureId, units.DefaultUnitOfMeasureId);
            if (dispensing.IsFailure)
                return Result.Failure<IReadOnlyList<DispensableLotDto>>(dispensing.FirstError);

            items.Add(new DispensableLotDto(
                lot.StockLotId, lot.LotNumber, lot.ExpiryDate, lot.AvailableQuantity, index == 0,
                dispensing.Value, units.StockUnitOfMeasureId, units.DefaultUnitOfMeasureId));
        }

        return Result.Success<IReadOnlyList<DispensableLotDto>>(items);
    }
}

// ---- Dispense read ---------------------------------------------------------------------------

internal static class DispenseReader
{
    internal static async Task<List<DispenseDto>> BuildAsync(
        IApplicationDbContext dbContext, IQueryable<Dispense> query, CancellationToken cancellationToken)
    {
        var dispenses = await query.ToListAsync(cancellationToken);

        if (dispenses.Count == 0)
            return [];

        var ids = dispenses.Select(d => d.Id).ToList();

        var lines = await dbContext.DispenseLines.AsNoTracking()
            .Where(l => ids.Contains(l.DispenseId))
            .Select(l => new
            {
                Line = l,
                MedicationName = dbContext.MedicationConcepts.Where(c => c.Id == l.MedicationConceptId)
                    .Select(c => c.GenericNameEn).FirstOrDefault(),
                ProductName = dbContext.MedicationProducts.Where(p => p.Id == l.MedicationProductId)
                    .Select(p => p.BrandNameEn).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var patientIds = dispenses.Select(d => d.PatientId).Distinct().ToList();
        var patients = await dbContext.Patients.AsNoTracking()
            .Where(p => patientIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Mrn, p.Name.FirstName, p.Name.LastName })
            .ToDictionaryAsync(p => p.Id, p => new { p.Mrn, Name = $"{p.FirstName} {p.LastName}" }, cancellationToken);

        var locationIds = dispenses.Select(d => d.PharmacyLocationId).Distinct().ToList();
        var locations = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => locationIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, l => l.NameEn, cancellationToken);

        var userIds = dispenses.Select(d => d.DispensedByUserId)
            .Concat(dispenses.Where(d => d.CheckedByUserId is not null).Select(d => d.CheckedByUserId!.Value))
            .Concat(dispenses.Where(d => d.ReversedByUserId is not null).Select(d => d.ReversedByUserId!.Value))
            .Concat(dispenses.Where(d => d.ReversalWitnessUserId is not null).Select(d => d.ReversalWitnessUserId!.Value))
            .Concat(dispenses.Where(d => d.ReceivedByUserId is not null).Select(d => d.ReceivedByUserId!.Value))
            .Distinct().ToList();
        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, u.Name.FirstName, u.Name.LastName })
            .ToDictionaryAsync(u => u.Id, u => $"{u.FirstName} {u.LastName}", cancellationToken);

        return dispenses.Select(d => new DispenseDto(
            d.Id,
            d.Number,
            d.PharmacyOrderId,
            d.PatientId,
            patients.GetValueOrDefault(d.PatientId)?.Name ?? string.Empty,
            patients.GetValueOrDefault(d.PatientId)?.Mrn,
            d.PharmacyLocationId,
            locations.GetValueOrDefault(d.PharmacyLocationId, string.Empty),
            d.Status,
            d.DispensedByUserId,
            users.GetValueOrDefault(d.DispensedByUserId, string.Empty),
            d.CheckedByUserId,
            d.CheckedByUserId is { } checkedBy ? users.GetValueOrDefault(checkedBy) : null,
            d.FinalizedAt,
            d.Notes,
            d.StockCommitError,
            d.StockIssueAttemptCount,
            d.LastStockIssueAttemptAt,
            d.ReversalOfDispenseId,
            d.ReversedAt,
            d.ReversedByUserId,
            d.ReversedByUserId is { } reversedBy ? users.GetValueOrDefault(reversedBy) : null,
            d.ReversalWitnessUserId,
            d.ReversalWitnessUserId is { } reversalWitness ? users.GetValueOrDefault(reversalWitness) : null,
            d.ReversalReason,
            d.DeliveredAt,
            d.ReceivedByUserId,
            d.ReceivedByUserId is { } receivedBy ? users.GetValueOrDefault(receivedBy) : null,
            lines.Where(l => l.Line.DispenseId == d.Id).Select(l => new DispenseLineDto(
                l.Line.Id,
                l.Line.MedicationConceptId,
                l.MedicationName ?? string.Empty,
                l.Line.MedicationProductId,
                l.ProductName ?? string.Empty,
                l.Line.InventoryItemId,
                l.Line.Quantity,
                l.Line.QuantityUnitOfMeasureId,
                l.Line.StockQuantity,
                l.Line.StockLotId,
                l.Line.LotNumber,
                l.Line.ExpiryDate,
                l.Line.InventoryTransactionId,
                l.Line.IsLotOverride,
                l.Line.SubstitutedForMedicationConceptId,
                l.Line.SubstitutionType,
                l.Line.SubstitutionReasonItemId,
                l.Line.IsSubstitution)).ToList())).ToList();
    }
}

public sealed record ListDispensesQuery(
    Guid? PharmacyOrderId = null,
    Guid? PatientId = null,
    DispenseStatus? Status = null,
    int Limit = 100) : IQuery<Result<IReadOnlyList<DispenseDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:dispensing:read";
}

public sealed class ListDispensesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListDispensesQuery, Result<IReadOnlyList<DispenseDto>>>
{
    public async Task<Result<IReadOnlyList<DispenseDto>>> Handle(ListDispensesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Dispenses.AsNoTracking();

        if (request.PharmacyOrderId is { } orderId)
            query = query.Where(d => d.PharmacyOrderId == orderId);

        if (request.PatientId is { } patientId)
            query = query.Where(d => d.PatientId == patientId);

        if (request.Status is { } status)
            query = query.Where(d => d.Status == status);

        var rows = await DispenseReader.BuildAsync(
            dbContext, query.Take(Math.Clamp(request.Limit, 1, 500)), cancellationToken);

        // Newest-first after materializing: SQLite cannot ORDER BY a DateTimeOffset.
        var sorted = rows.OrderByDescending(d => d.FinalizedAt ?? DateTimeOffset.MinValue).ThenBy(d => d.Number).ToList();

        return Result.Success<IReadOnlyList<DispenseDto>>(sorted);
    }
}

public sealed record GetDispenseQuery(Guid Id) : IQuery<Result<DispenseDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:dispensing:read";
}

public sealed class GetDispenseQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetDispenseQuery, Result<DispenseDto>>
{
    public async Task<Result<DispenseDto>> Handle(GetDispenseQuery request, CancellationToken cancellationToken)
    {
        var rows = await DispenseReader.BuildAsync(
            dbContext, dbContext.Dispenses.AsNoTracking().Where(d => d.Id == request.Id), cancellationToken);

        return rows.Count == 0
            ? Result.Failure<DispenseDto>(Error.NotFound("Dispense.NotFound", "The requested dispense does not exist."))
            : Result.Success(rows[0]);
    }
}

// ---- Finalize a dispense ---------------------------------------------------------------------

public sealed record DispenseLineInput(
    Guid MedicationProductId,
    decimal Quantity,
    Guid? StockLotId = null,
    Guid? LotOverrideReasonItemId = null,
    Guid? SubstitutionReasonItemId = null,
    Guid? SubstitutionApprovedByUserId = null,
    Guid? UnitOfMeasureId = null,
    string? LotOverrideComment = null);

/// <summary>
/// The single write that moves medication from the shelf to the patient (spec §24). One command
/// rather than draft-then-finalize because the two halves must not be able to drift: the lines, the
/// Inventory issues and the order's dispensed quantity all commit together, inside the transaction
/// the command pipeline opens.
///
/// If any Inventory issue fails, the whole command fails and nothing is committed -- the spec's rule
/// that a dispense is never final without a reconciled stock movement (§51).
/// </summary>
public sealed record FinalizeDispenseCommand(
    Guid PharmacyOrderId,
    Guid PharmacyLocationId,
    IReadOnlyList<DispenseLineInput> Lines,
    Guid? CheckedByUserId = null,
    string? Notes = null,
    /* HIS-082: the coded reason for dispensing against a discontinued order (spec §24). */
    Guid? RetrospectiveCorrectionReasonItemId = null,
    /* HIS-083: the coded reason for filling past a refill-too-soon or duplicate refusal (spec §13). */
    Guid? RefillOverrideReasonItemId = null,
    /* HIS-086: medicines whose barcode was scanned and matched at the counter (spec §21). */
    IReadOnlyList<Guid>? BarcodeConfirmedProductIds = null,
    /* HIS-086: look-alike medicines the dispenser confirmed in words -- "this one, not its neighbour". */
    IReadOnlyList<Guid>? LookAlikeConfirmedProductIds = null,
    /* HIS-086: the coded reason for proceeding without a control the policy asked for. */
    Guid? HighAlertOverrideReasonItemId = null,
    string? HighAlertOverrideComment = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:dispensing:dispense";

    public string EntityName => "Dispense";

    public string? EntityId => PharmacyOrderId.ToString();
}

public sealed class FinalizeDispenseCommandValidator : AbstractValidator<FinalizeDispenseCommand>
{
    public FinalizeDispenseCommandValidator()
    {
        RuleFor(x => x.PharmacyOrderId).NotEmpty();
        RuleFor(x => x.PharmacyLocationId).NotEmpty();
        RuleFor(x => x.Lines).NotEmpty().WithMessage("A dispense must have at least one line.");
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.MedicationProductId).NotEmpty();
            line.RuleFor(l => l.Quantity).GreaterThan(0);
            line.RuleFor(l => l.LotOverrideComment).MaximumLength(500);
        });
    }
}

public sealed class FinalizeDispenseCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IInventoryStockGateway stockGateway,
    IControlledDrugRegistrar controlledDrugRegistrar,
    IDocumentNumberGenerator documentNumberGenerator,
    ICurrentUserService currentUser,
    IDateTimeProvider clock,
    IPharmacyUnitConversionService unitConversions,
    ILotSelectionService lotSelection,
    IPharmacyReservationService reservations,
    IOutpatientRefillGate refillGate,
    IHighAlertPolicyResolver highAlertPolicies,
    IInventoryConcurrencyLock concurrencyLock) : IRequestHandler<FinalizeDispenseCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(FinalizeDispenseCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } pharmacistId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        // Same gate as verification (spec §42; HIS-098): the licence is what makes the act lawful.
        if (await PharmacyCredentialGate.CheckAsync(
                dbContext, pharmacistId, DateOnly.FromDateTime(clock.UtcNow.UtcDateTime), cancellationToken)
            is { } credentialBlock)
        {
            return Result.Failure<Guid>(credentialBlock);
        }

        var order = await dbContext.PharmacyOrders.FirstOrDefaultAsync(o => o.Id == request.PharmacyOrderId, cancellationToken);

        if (order is null)
            return Result.Failure<Guid>(Error.NotFound("PharmacyOrder.NotFound", "The requested pharmacy order does not exist."));

        // The outpatient rules, if this order is a prescription: too soon, duplicate elsewhere,
        // expired, exhausted (spec §13; HIS-083). An inpatient order has no prescription and the
        // check comes back as "does not apply".
        var refill = await refillGate.CheckAsync(order, null, cancellationToken);

        var guard = await CheckOrderIsDispensableAsync(order, request, refill, cancellationToken);
        if (guard is not null)
            return Result.Failure<Guid>(guard);

        var location = await dbContext.PharmacyLocations.AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == request.PharmacyLocationId && l.IsActive, cancellationToken);

        if (location is null)
            return Result.Failure<Guid>(Error.Validation("Dispense.InvalidLocation", "The selected pharmacy location is not active."));

        if (request.CheckedByUserId is { } checkerId)
        {
            if (checkerId == pharmacistId)
            {
                return Result.Failure<Guid>(Error.Validation(
                    "Dispense.SelfCheck", "An independent check must be performed by a second pharmacist."));
            }

            var checkerExists = await dbContext.AppUsers.AsNoTracking()
                .AnyAsync(u => u.Id == checkerId && u.IsActive, cancellationToken);

            if (!checkerExists)
                return Result.Failure<Guid>(Error.Validation("Dispense.InvalidChecker", "The specified checking pharmacist does not exist."));
        }

        var productsResult = await LoadProductsAsync(request, order, location, cancellationToken);
        if (productsResult.IsFailure)
            return Result.Failure<Guid>(productsResult.FirstError);

        var products = productsResult.Value;

        // What this facility asks for before a high-alert, controlled, hazardous or look-alike
        // medicine leaves the counter, and whether it has been done (spec §21; HIS-086).
        var controlsResult = await HighAlertEnforcement.EvaluateAsync(
            dbContext, highAlertPolicies, request, order, location,
            products.Values.Select(p => new HighAlertProduct(p.Id, p.MedicationConceptId, p.IsControlled, p.IsHazardous, p.IsHighAlert)).ToList(),
            clock.UtcNow, cancellationToken);

        if (controlsResult.IsFailure)
            return Result.Failure<Guid>(controlsResult.FirstError);

        var controls = controlsResult.Value;

        var number = await documentNumberGenerator.GenerateAsync("DISP", cancellationToken);

        Dispense dispense;

        try
        {
            dispense = Dispense.Create(
                number, order.Id, order.PatientId, order.EncounterId, request.PharmacyLocationId,
                pharmacistId, request.CheckedByUserId, request.Notes,
                retrospectiveCorrectionReasonItemId: request.RetrospectiveCorrectionReasonItemId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Dispense.InvalidRequest", ex.Message));
        }

        await unitOfWork.Repository<Dispense>().AddAsync(dispense, cancellationToken);

        var lines = new List<DispenseLine>();
        var allocations = new List<LotAllocation>();
        var heldLineIds = new HashSet<Guid>();

        var alternativeTypes = await LoadAlternativeTypesAsync(order, products.Values, cancellationToken);

        // The hold placed at verification (HIS-074), if it is still Inventory's live one: a line on
        // the same item at this warehouse draws from it rather than from the shelf.
        var hold = order.StockReservationId is { } reservationId
            ? await stockGateway.GetReservationAsync(reservationId, cancellationToken)
            : null;

        if (hold is not null && (hold.Status != ReservationStatus.Active || hold.WarehouseId != location.WarehouseId))
            hold = null;

        foreach (var input in request.Lines)
        {
            var product = products[input.MedicationProductId];
            var isSubstitution = product.MedicationConceptId != order.MedicationConceptId;

            // Every quantity is kept in the product's dispensing unit and issued in the item's stock
            // unit (HIS-071): 20 tablets of a 10-tablet box is a line of 20 and a ledger row of 2.
            var profile = await unitConversions.GetProfileAsync(product.Id, cancellationToken);
            if (profile.IsFailure)
                return Result.Failure<Guid>(profile.FirstError);

            var dispensingQuantity = unitConversions.ToDispensingUnits(profile.Value, input.Quantity, input.UnitOfMeasureId);
            if (dispensingQuantity.IsFailure)
                return Result.Failure<Guid>(dispensingQuantity.FirstError);

            var stockQuantity = unitConversions.ToStockUnits(profile.Value, input.Quantity, input.UnitOfMeasureId);
            if (stockQuantity.IsFailure)
                return Result.Failure<Guid>(stockQuantity.FirstError);

            // The lot is decided here, against the same evaluation the screen showed (spec §10;
            // HIS-073): the suggestion unless the pharmacist named another eligible lot with a
            // reason; a lot the shelf-life rule blocks only when policy allows it; quarantined,
            // recalled and expired lots never. The Inventory issue is then lot-explicit.
            // A held line's lot is the hold's lot -- the decision was made at verification under the
            // same rule, and the held quantity is in Reserved, where the suggestion does not look.
            var drawsOnHold = hold is not null && hold.ItemId == product.InventoryItemId
                              && (input.StockLotId is null || input.StockLotId == hold.StockLotId)
                              && stockQuantity.Value <= hold.RemainingQuantity;

            // A held line's lot is the hold's lot and its quantity is already reserved, so there is
            // nothing to spread: one share, as before.
            var lotDecision = drawsOnHold
                ? Result.Success(LotDecision.Single(hold!.StockLotId ?? Guid.Empty, isOverride: false) with
                {
                    Shares = [new LotShare(hold!.StockLotId ?? Guid.Empty, stockQuantity.Value, 1, null, null)],
                })
                : await DecideLotAsync(
                    product.Id, request.PharmacyLocationId, order.Id, input, stockQuantity.Value, cancellationToken);
            if (lotDecision.IsFailure)
                return Result.Failure<Guid>(lotDecision.FirstError);

            var line = DispenseLine.Create(
                dispense.Id,
                product.MedicationConceptId,
                product.Id,
                product.InventoryItemId,
                dispensingQuantity.Value,
                lotDecision.Value.PrimaryStockLotId == Guid.Empty ? null : lotDecision.Value.PrimaryStockLotId,
                isLotOverride: lotDecision.Value.IsOverride,
                lotOverrideReasonItemId: lotDecision.Value.IsOverride ? input.LotOverrideReasonItemId : null,
                lotOverrideComment: lotDecision.Value.IsOverride ? input.LotOverrideComment : null,
                substitutedForMedicationConceptId: isSubstitution ? order.MedicationConceptId : null,
                substitutionType: isSubstitution ? alternativeTypes.GetValueOrDefault(product.MedicationConceptId) : null,
                substitutionReasonItemId: isSubstitution ? input.SubstitutionReasonItemId : null,
                substitutionApprovedByUserId: isSubstitution ? input.SubstitutionApprovedByUserId : null);

            line.SetUnits(profile.Value.DefaultUnitOfMeasureId, stockQuantity.Value);

            // The split is recorded on the line before the stock is committed, so the issue loop has
            // one row to post against per lot and a retry reconciles to the same rows (HIS-106).
            if (lotDecision.Value.PrimaryStockLotId != Guid.Empty)
                allocations.AddRange(line.AllocateLots(lotDecision.Value.Shares));

            lines.Add(line);

            if (drawsOnHold)
                heldLineIds.Add(line.Id);
        }

        dispense.BeginStockCommit(clock.UtcNow);
        dbContext.DispenseLines.AddRange(lines);

        // Children of lines that are themselves Added cascade, but these are added explicitly for the
        // same reason every other child in this codebase is: the Id is assigned in the entity, so a
        // line that is already tracked would have its allocations inferred Modified (HIS-104).
        dbContext.DispenseLineLotAllocations.AddRange(allocations);

        foreach (var taken in controls.Overrides)
        {
            dbContext.HighAlertOverrides.Add(HighAlertOverride.Create(
                dispense.Id, taken.MedicationConceptId, request.PharmacyLocationId, taken.MedicationClass,
                taken.Control, taken.ReasonItemId, pharmacistId, clock.UtcNow, request.HighAlertOverrideComment));
        }

        // The fill count, the stock issue and the save are one transaction, and the prescription is
        // LOCKED for the whole of it (HIS-161).
        //
        // Before this, the only lock in the path was keyed on item and warehouse -- correct for the stock
        // balance it guards, and useless here: two fills of the SAME prescription for the same drug take
        // that same pair lock without being serialised against each other's counter, while two fills of
        // DIFFERENT prescriptions for that drug are serialised for no reason. The key was the item; the
        // thing being counted is the prescription.
        //
        // The re-read below is deliberately inside the lock. The refill gate reads with AsNoTracking, so
        // this is the first tracking read of the row and it therefore sees the committed truth rather
        // than whatever the gate saw a few milliseconds earlier -- which is the whole point. Reading it
        // before taking the lock would have produced a gate that enforces nothing.
        return await unitOfWork.ExecuteInTransactionAsync(
            async token =>
            {
                if (refill.Prescription is { } prescribed)
                {
                    await concurrencyLock.AcquireAsync(prescribed.Id, token);

                    var prescription = await dbContext.OutpatientPrescriptions
                        .FirstAsync(x => x.Id == prescribed.Id, token);

                    try
                    {
                        prescription.RecordFill(clock.UtcNow);
                    }
                    catch (InvalidOperationException ex)
                    {
                        // The aggregate already refuses an exhausted or closed prescription; until this
                        // task that refusal could only be reached by a caller who had already passed the
                        // gate, so it surfaced as an unhandled exception. A second filler who lost the
                        // race is an ordinary refusal, not a fault.
                        return Result.Failure<Guid>(Error.Conflict("OutpatientPrescription.NoFillsRemaining", ex.Message));
                    }

                    dbContext.OutpatientPrescriptionFills.Add(OutpatientPrescriptionFill.Create(
                        prescription.Id,
                        dispense.Id,
                        prescription.FillsUsed,
                        lines.Sum(l => l.Quantity),
                        clock.UtcNow,
                        pharmacistId,
                        prescription.DaysSupply,
                        refill.IsBlocked ? refill.Block : null,
                        refill.IsBlocked ? request.RefillOverrideReasonItemId : null));
                }

                var codes = products.ToDictionary(p => p.Key, p => p.Value.MedicationCode);

                try
                {
                    await StockIssuer.IssueAsync(
                        new StockIssuer.Context(dbContext, stockGateway, controlledDrugRegistrar, reservations, clock),
                        dispense, order, location.WarehouseId, location.WarehouseLocationId, lines, heldLineIds, hold,
                        pharmacistId, request.CheckedByUserId, codes, token);
                }
                catch (ControlledCustodyRefusedException ex)
                {
                    // The custody matrix refused this person for this schedule here (spec §22; HIS-090).
                    // Nothing is saved: the stock issue and its register entry are one decision.
                    return Result.Failure<Guid>(Error.Forbidden("ControlledAuthorization.NotAuthorized", ex.Message));
                }

                await unitOfWork.SaveChangesAsync(token);

                // A refusal is not a failure of the command: the dispense is on record in
                // StockIssuePending with the reason, the lines that issued stand, and "Retry issue"
                // sends the rest (spec §24).
                return Result.Success(dispense.Id);
            },
            cancellationToken);
    }

    /// <summary>Dispensing against a discontinued order is its own permission, held by few (spec §24).</summary>
    public const string RetrospectiveCorrectionPermission = "pharmacy:dispensing:retrospective-correction";

    /// <summary>The coded reasons a retrospective correction may give.</summary>
    public const string RetrospectiveCorrectionReasonCatalog = "reason-retrospective-dispense";

    /// <summary>
    /// The §13 refill rules at the dispensing boundary (HIS-083). A refusal a pharmacist may not
    /// judge -- expired, not yet valid, no fills left -- is final: only the prescriber can write
    /// another prescription. A refusal they can judge, too-soon or a duplicate elsewhere, takes the
    /// override permission and a coded reason, and the reason is stored on the fill so the pharmacy
    /// can count how often its own tolerance is being filled past.
    /// </summary>
    private async Task<Error?> CheckRefillAsync(
        FinalizeDispenseCommand request, RefillCheck refill, CancellationToken cancellationToken)
    {
        if (!refill.Applies)
        {
            return request.RefillOverrideReasonItemId is null
                ? null
                : Error.Validation(
                    "Dispense.RefillOverrideNotApplicable",
                    "A refill override belongs only to a dispense against an outpatient prescription.");
        }

        if (!refill.IsBlocked)
        {
            return request.RefillOverrideReasonItemId is null
                ? null
                : Error.Validation(
                    "Dispense.RefillOverrideNotApplicable",
                    "This prescription may be filled; there is nothing to override.");
        }

        if (!refill.IsOverridable)
        {
            return Error.Conflict(
                $"Dispense.Refill{refill.Block}",
                RefillRefusal(refill));
        }

        if (request.RefillOverrideReasonItemId is not { } reasonItemId)
            return Error.Conflict($"Dispense.Refill{refill.Block}", RefillRefusal(refill));

        if (!currentUser.HasPermission(RefillOverridePermission))
        {
            return Error.Forbidden(
                "Dispense.RefillOverrideNotAllowed",
                "Filling past this refusal needs the refill-override permission.");
        }

        var reasonIsValid = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .AnyAsync(
                i => i.Id == reasonItemId && i.IsActive
                     && dbContext.ClinicalCatalogs.Any(c => c.Id == i.CatalogId && c.Code == RefillOverrideReasonCatalog),
                cancellationToken);

        return reasonIsValid
            ? null
            : Error.Validation(
                "Dispense.InvalidRefillOverrideReason", "Choose a refill-override reason from the catalogue.");
    }

    private static string RefillRefusal(RefillCheck refill) => refill.Block switch
    {
        RefillBlockReason.NotYetValid => "This prescription is not valid yet.",
        RefillBlockReason.Expired => "This prescription has expired; the patient needs a new one.",
        RefillBlockReason.NoFillsRemaining => "This prescription has no fills left.",
        RefillBlockReason.TooSoon => refill.EarliestNextFill is { } earliest
            ? $"Too soon: the previous supply runs to {earliest:yyyy-MM-dd}."
            : "Too soon: not enough of the previous supply has been used.",
        RefillBlockReason.DuplicateDispense => refill.DuplicateMedicationDisplay is { Length: > 0 } display
            ? $"The same medicine ({display}) was already dispensed to this patient recently."
            : "The same medicine was already dispensed to this patient recently.",
        _ => "This prescription cannot be filled.",
    };

    /// <summary>Filling past a refill refusal is its own permission and its own coded reason (spec §13).</summary>
    public const string RefillOverridePermission = "pharmacy:outpatient:override-refill";

    /// <summary>The coded reasons a refill override may give.</summary>
    public const string RefillOverrideReasonCatalog = "reason-refill-override";

    private async Task<Error?> CheckOrderIsDispensableAsync(
        PharmacyOrder order, FinalizeDispenseCommand request, RefillCheck refill, CancellationToken cancellationToken)
    {
        if (!order.AllowsDispensing)
        {
            // A discontinued order is the one refusal with a way through (spec §24): a dose that
            // physically left the shelf before the stop reached the pharmacy still has to be
            // recorded, and the alternative -- an unrecorded dose -- is worse than a documented
            // exception. It takes its own permission and a coded reason, so it is countable.
            if (order.Status is not PharmacyOrderStatus.Discontinued)
            {
                return Error.Conflict(
                    "Dispense.OrderNotReady",
                    $"An order in status '{order.Status}' cannot be dispensed against.");
            }

            if (request.RetrospectiveCorrectionReasonItemId is not { } reasonItemId)
            {
                return Error.Conflict(
                    "Dispense.OrderDiscontinued",
                    "This order was discontinued. Recording a dose given before the stop needs a retrospective-correction reason.");
            }

            if (!currentUser.HasPermission(RetrospectiveCorrectionPermission))
            {
                return Error.Forbidden(
                    "Dispense.RetrospectiveCorrectionNotAllowed",
                    "Dispensing against a discontinued order needs the retrospective-correction permission.");
            }

            var reasonIsValid = await dbContext.ClinicalCatalogItems.AsNoTracking()
                .AnyAsync(
                    i => i.Id == reasonItemId && i.IsActive
                         && dbContext.ClinicalCatalogs.Any(c => c.Id == i.CatalogId && c.Code == RetrospectiveCorrectionReasonCatalog),
                    cancellationToken);

            if (!reasonIsValid)
            {
                return Error.Validation(
                    "Dispense.InvalidRetrospectiveCorrectionReason",
                    "Choose a retrospective-correction reason from the catalogue.");
            }
        }
        else if (request.RetrospectiveCorrectionReasonItemId is not null)
        {
            return Error.Validation(
                "Dispense.RetrospectiveCorrectionNotApplicable",
                "A retrospective-correction reason belongs only to a dispense against a discontinued order.");
        }

        if (order.MedicationConceptId is null)
            return Error.Conflict("Dispense.MedicationUnresolved", "Map this order to a catalog medication before dispensing.");

        // Verification is a precondition for dispensing, and it has to be a verification of the
        // version being dispensed -- an amended order needs a fresh review (spec §16, §24).
        var verified = await dbContext.PharmacyVerifications.AsNoTracking()
            .AnyAsync(
                v => v.PharmacyOrderId == order.Id
                     && v.OrderVersion == order.OrderVersion
                     && (v.Outcome == VerificationOutcome.Verified || v.Outcome == VerificationOutcome.VerifiedWithIntervention),
                cancellationToken);

        if (!verified)
            return Error.Conflict("Dispense.NotVerified", "This order has no pharmacist verification for its current version.");

        var openClarifications = await dbContext.PrescriberClarifications.AsNoTracking()
            .AnyAsync(c => c.PharmacyOrderId == order.Id && c.Status == ClarificationStatus.Open, cancellationToken);

        if (openClarifications)
            return Error.Conflict("Dispense.OpenClarification", "This order has an unanswered prescriber clarification.");

        if (await CheckRefillAsync(request, refill, cancellationToken) is { } refillError)
            return refillError;

        var requestedTotal = request.Lines.Sum(l => l.Quantity);

        if (order.RemainingQuantity is { } remaining && requestedTotal > remaining)
        {
            return Error.Conflict(
                "Dispense.ExceedsRemaining",
                $"This order has {remaining} remaining; {requestedTotal} was requested.");
        }

        return null;
    }

    /// <summary>
    /// Which lots this line draws on, in the policy's own order. One share is the ordinary case; more
    /// than one happens when no single eligible lot covers the quantity (HIS-106).
    /// </summary>
    private sealed record LotDecision(IReadOnlyList<LotShare> Shares, bool IsOverride)
    {
        public static LotDecision Single(Guid stockLotId, bool isOverride, string? lotNumber = null, DateOnly? expiry = null) =>
            new([new LotShare(stockLotId, 0m, 1, lotNumber, expiry)], isOverride);

        /// <summary>The primary lot, for the line's own snapshot columns.</summary>
        public Guid PrimaryStockLotId => Shares.Count > 0 ? Shares[0].StockLotId : Guid.Empty;
    }

    /// <summary>
    /// Turns the pharmacist's lot input into the lot that will be issued (spec §10). No lot named:
    /// the suggestion, or a refusal when the medication requires an explicit lot or nothing is
    /// eligible. A lot named: it must be a candidate (available, not recalled, not expired); if the
    /// shelf-life rule blocks it the policy must allow that override; if it is not the suggestion the
    /// policy must allow lot overrides; either way a coded reason is required.
    /// </summary>
    private async Task<Result<LotDecision>> DecideLotAsync(
        Guid productId, Guid locationId, Guid orderId, DispenseLineInput input, decimal stockQuantity, CancellationToken cancellationToken)
    {
        var evaluation = await lotSelection.EvaluateAsync(productId, locationId, orderId, cancellationToken);
        if (evaluation.IsFailure)
            return Result.Failure<LotDecision>(evaluation.FirstError);

        var suggestions = evaluation.Value;

        if (input.StockLotId is null)
        {
            if (suggestions.Rule == LotSelectionRule.SpecificLotRequired)
            {
                return Result.Failure<LotDecision>(Error.Validation(
                    "Dispense.LotRequired", "This medication requires the pharmacist to name the lot; no lot is suggested for it."));
            }

            if (suggestions.SuggestedStockLotId is null)
            {
                return Result.Failure<LotDecision>(Error.Validation(
                    "Dispense.NoEligibleLot",
                    $"No lot at this location keeps {suggestions.RequiredShelfLifeDays} days of shelf life for this order; choose a lot with a reason if policy allows, or transfer stock."));
            }

            // Nobody named a lot, so the policy's ranking decides -- and when the first lot is short
            // the quantity carries on into the next one rather than being refused (HIS-106). This is
            // the only path that spreads: a named lot means that lot.
            var eligible = suggestions.Lots
                .Where(l => l.IsEligible && l.AvailableQuantity > 0)
                .Select(l => new LotCandidate(l.StockLotId, l.AvailableQuantity, l.Rank, l.LotNumber, l.ExpiryDate))
                .ToList();

            var allocation = LotAllocator.Allocate(eligible, stockQuantity);

            if (!allocation.IsComplete)
            {
                // The numbers are in the message on purpose: "3 short of 30 across 2 lots" tells a
                // pharmacist whether to wait for a delivery, and "insufficient stock" does not.
                return Result.Failure<LotDecision>(Error.Conflict(
                    "Dispense.LotsCannotCoverQuantity",
                    $"The eligible lots at this location hold {stockQuantity - allocation.Shortfall} of the {stockQuantity} needed "
                    + $"({allocation.Shortfall} short across {allocation.Shares.Count} lot(s)). Nothing has been dispensed; "
                    + "transfer stock, or dispense a smaller quantity."));
            }

            return Result.Success(new LotDecision(allocation.Shares, IsOverride: false));
        }

        var chosen = suggestions.Lots.FirstOrDefault(l => l.StockLotId == input.StockLotId);

        if (chosen is null)
        {
            return Result.Failure<LotDecision>(Error.Validation(
                "Dispense.LotNotEligible", "That lot is not dispensable here: it is quarantined, recalled, expired, damaged or not in stock at this location."));
        }

        // Under a specific-lot rule nothing is suggested, so naming a lot is the rule being followed,
        // not departed from; only a rule with a suggestion can be overridden.
        var isOverride = suggestions.SuggestedStockLotId is not null && chosen.StockLotId != suggestions.SuggestedStockLotId;

        if (!chosen.IsEligible)
        {
            if (!suggestions.AllowShortShelfLifeOverride)
            {
                return Result.Failure<LotDecision>(Error.Validation(
                    "Dispense.LotShelfLifeTooShort",
                    $"Lot {chosen.LotNumber} keeps {chosen.RemainingShelfLifeDays} days of shelf life; this order needs {suggestions.RequiredShelfLifeDays}, and policy does not allow overriding that."));
            }

            isOverride = true;
        }
        else if (isOverride && !suggestions.AllowLotOverride)
        {
            return Result.Failure<LotDecision>(Error.Validation(
                "Dispense.LotOverrideNotAllowed", "Policy does not allow dispensing a lot other than the suggested one."));
        }

        if (isOverride && input.LotOverrideReasonItemId is null)
        {
            return Result.Failure<LotDecision>(Error.Validation(
                "Dispense.LotOverrideNeedsReason", "Dispensing a lot other than the suggested one needs a coded reason."));
        }

        if (isOverride)
        {
            var reasonExists = await dbContext.ClinicalCatalogItems.AsNoTracking()
                .AnyAsync(i => i.Id == input.LotOverrideReasonItemId && i.IsActive, cancellationToken);

            if (!reasonExists)
                return Result.Failure<LotDecision>(Error.Validation("Dispense.InvalidLotOverrideReason", "The lot override reason does not exist."));
        }

        // A named lot is a named lot: it is not topped up from the next one, because the pharmacist
        // asked for this stock specifically. It is also NOT refused here when it is short -- that
        // path belongs to Inventory, and HIS-075 settled what happens: the refusal comes back as
        // Stock.InsufficientStock, the dispense is recorded StockIssuePending with the reason on it,
        // and "Retry issue" re-sends the same line under the same key once the stock arrives.
        // Refusing the command here instead would throw the dispense away along with its reason, and
        // leave nothing to retry. (An earlier draft of HIS-106 did exactly that and broke four tests
        // that exist to protect this behaviour.)
        return Result.Success(new LotDecision(
            [new LotShare(chosen.StockLotId, stockQuantity, chosen.Rank, chosen.LotNumber, chosen.ExpiryDate)],
            isOverride));
    }

    /// <summary>
    /// Loads the products and enforces the checks that make a product dispensable here: it belongs to
    /// the ordered medication, and the location is authorized for its risk class (spec §4, §22, §35).
    /// </summary>
    private async Task<Result<Dictionary<Guid, ProductRow>>> LoadProductsAsync(
        FinalizeDispenseCommand request, PharmacyOrder order, PharmacyLocation location, CancellationToken cancellationToken)
    {
        var productIds = request.Lines.Select(l => l.MedicationProductId).Distinct().ToList();

        var products = await dbContext.MedicationProducts.AsNoTracking()
            .Where(p => productIds.Contains(p.Id) && p.IsActive)
            .Join(dbContext.MedicationConcepts.AsNoTracking(), p => p.MedicationConceptId, c => c.Id,
                (p, c) => new ProductRow(
                    p.Id, p.MedicationConceptId, c.Code, p.InventoryItemId, c.IsControlled, c.IsHazardous, c.IsHighAlert))
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        foreach (var productId in productIds)
        {
            if (!products.TryGetValue(productId, out var product))
            {
                return Result.Failure<Dictionary<Guid, ProductRow>>(Error.Validation(
                    "Dispense.InvalidProduct", "One of the selected products does not exist or is no longer active."));
            }

            if (product.MedicationConceptId != order.MedicationConceptId)
            {
                var substitutionGuard = await CheckSubstitutionAsync(product, order, request, cancellationToken);

                if (substitutionGuard is not null)
                    return Result.Failure<Dictionary<Guid, ProductRow>>(substitutionGuard);
            }

            if (product.IsControlled && !location.AllowsControlledDrugs)
            {
                return Result.Failure<Dictionary<Guid, ProductRow>>(Error.Conflict(
                    "Dispense.LocationNotAuthorizedForControlled",
                    "This pharmacy location is not authorized to dispense controlled medications."));
            }

            if (product.IsHazardous && !location.AllowsHazardous)
            {
                return Result.Failure<Dictionary<Guid, ProductRow>>(Error.Conflict(
                    "Dispense.LocationNotAuthorizedForHazardous",
                    "This pharmacy location is not authorized to dispense hazardous medications."));
            }

        }

        return Result.Success(products);
    }

    /// <summary>
    /// Dispensing something other than what was ordered (spec §40). Permitted only along a governed
    /// <see cref="MedicationAlternative"/> relationship, with a coded reason, and — where the
    /// relationship says so — the prescriber's agreement. Anything else is not a substitution, it is a
    /// different medication.
    /// </summary>
    private async Task<Error?> CheckSubstitutionAsync(
        ProductRow product, PharmacyOrder order, FinalizeDispenseCommand request, CancellationToken cancellationToken)
    {
        var input = request.Lines.First(l => l.MedicationProductId == product.Id);

        var alternative = await dbContext.MedicationAlternatives.AsNoTracking()
            .FirstOrDefaultAsync(
                a => a.IsActive
                     && a.MedicationConceptId == order.MedicationConceptId
                     && a.AlternativeConceptId == product.MedicationConceptId,
                cancellationToken);

        if (alternative is null)
        {
            return Error.Conflict(
                "Dispense.SubstitutionNotGoverned",
                "This product is not an approved alternative for the ordered medication.");
        }

        if (input.SubstitutionReasonItemId is not { } reasonItemId)
            return Error.Validation("Dispense.SubstitutionReasonRequired", "A substitution requires a coded reason.");

        var reasonValid = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .AnyAsync(i => i.Id == reasonItemId && i.IsActive, cancellationToken);

        if (!reasonValid)
            return Error.Validation("Dispense.InvalidSubstitutionReason", "The selected substitution reason is not a valid catalog entry.");

        // What the hospital allows for this kind of swap (spec §40; HIS-097). Where it has written
        // no rule, the governed alternative row's own flag still decides, so a hospital with an empty
        // rules table behaves exactly as it did before.
        var facilityId = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.Id == request.PharmacyLocationId)
            .Select(l => dbContext.Warehouses.Where(w => w.Id == l.WarehouseId).Select(w => w.FacilityId).FirstOrDefault())
            .FirstOrDefaultAsync(cancellationToken);

        var decision = await SubstitutionGate.ResolveAsync(
            dbContext,
            order.MedicationConceptId!.Value,
            product.MedicationConceptId,
            alternative.AlternativeType,
            alternative.RequiresPrescriberApproval,
            facilityId,
            DateOnly.FromDateTime(clock.UtcNow.UtcDateTime),
            cancellationToken);

        if (decision.Decision is SubstitutionDecision.Forbidden)
        {
            return Error.Conflict(
                "Dispense.SubstitutionForbidden",
                "This hospital does not permit that substitution. Ask the prescriber to change the order.");
        }

        // The prescriber's agreement is a row somebody answered, not a user id in the request: the
        // old check was satisfied by whoever held the pharmacist's permission supplying their own.
        if (decision.Decision is SubstitutionDecision.RequiresAcknowledgement
            && !await SubstitutionGate.IsAcknowledgedAsync(
                dbContext, order.Id, order.MedicationConceptId.Value, product.MedicationConceptId, cancellationToken))
        {
            return Error.Conflict(
                "Dispense.SubstitutionApprovalRequired",
                "This substitution requires the prescriber's agreement. Raise it and dispense once they have answered.");
        }

        return null;
    }

    /// <summary>
    /// How each substituted medication relates to the ordered one, read from the governance rows the
    /// substitution check already validated so the line records the relationship rather than guessing it.
    /// </summary>
    private async Task<Dictionary<Guid, MedicationAlternativeType?>> LoadAlternativeTypesAsync(
        PharmacyOrder order, IEnumerable<ProductRow> products, CancellationToken cancellationToken)
    {
        var substitutedConceptIds = products
            .Select(p => p.MedicationConceptId)
            .Where(conceptId => conceptId != order.MedicationConceptId)
            .Distinct()
            .ToList();

        if (substitutedConceptIds.Count == 0)
            return [];

        var rows = await dbContext.MedicationAlternatives.AsNoTracking()
            .Where(a => a.IsActive
                        && a.MedicationConceptId == order.MedicationConceptId
                        && substitutedConceptIds.Contains(a.AlternativeConceptId))
            .Select(a => new { a.AlternativeConceptId, a.AlternativeType })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(a => a.AlternativeConceptId, a => (MedicationAlternativeType?)a.AlternativeType);
    }

    private sealed record ProductRow(
        Guid Id, Guid MedicationConceptId, string MedicationCode, Guid InventoryItemId,
        bool IsControlled, bool IsHazardous, bool IsHighAlert);
}

// ---- Stock issue: shared by finalize and retry (HIS-075) ---------------------------------------

/// <summary>
/// Issues every line that has no Inventory transaction yet, in order, and settles the dispense:
/// complete when all issued, <see cref="DispenseStatus.StockIssuePending"/> with the refusal when one
/// was refused (the lines before it keep their issues; the ones after it are not attempted, so the
/// retry sends them together). The register entries and the charge facts are raised only for the
/// lines that issued in this attempt, so a retry never posts them twice. Every issue is idempotent
/// on the line's source key, so a retried line that did in fact issue reconciles to its transaction.
/// </summary>
internal static class StockIssuer
{
    internal sealed record Context(
        IApplicationDbContext DbContext,
        IInventoryStockGateway StockGateway,
        IControlledDrugRegistrar ControlledDrugRegistrar,
        IPharmacyReservationService Reservations,
        IDateTimeProvider Clock);

    internal static async Task<bool> IssueAsync(
        Context context,
        Dispense dispense,
        PharmacyOrder order,
        Guid warehouseId,
        Guid? warehouseLocationId,
        IReadOnlyList<DispenseLine> lines,
        IReadOnlySet<Guid> heldLineIds,
        StockReservationSnapshot? hold,
        Guid pharmacistId,
        Guid? checkedByUserId,
        IReadOnlyDictionary<Guid, string> medicationCodesByProduct,
        CancellationToken cancellationToken)
    {
        var issuedNow = new List<DispenseLine>();
        Error? refusal = null;

        foreach (var line in lines.Where(l => l.InventoryTransactionId is null))
        {
            if (heldLineIds.Contains(line.Id) && hold is not null)
            {
                var held = await context.StockGateway.ConvertReservationToIssueAsync(
                    new ReservationIssueRequest(hold.Id, line.StockQuantity ?? line.Quantity, line.StockSourceKey, ReasonCode: "PHARMACY-DISPENSE"),
                    cancellationToken);

                if (held.IsFailure)
                {
                    refusal = held.FirstError;
                    break;
                }

                line.AttachInventoryTransaction(held.Value);

                foreach (var allocation in line.Allocations.Where(a => a.InventoryTransactionId is null))
                    allocation.AttachInventoryTransaction(held.Value);

                issuedNow.Add(line);
                continue;
            }

            // One movement per lot (HIS-106). The ledger never records a blended issue: a recall five
            // years from now has to be able to say how much of THIS lot went to this patient, and an
            // issue that averaged two lots cannot answer that.
            //
            // The source key is suffixed per lot so each movement keeps its own idempotency: a
            // retried finalize reconciles lot by lot instead of seeing one key already used and
            // skipping the rest.
            var parts = line.Allocations.Where(a => a.InventoryTransactionId is null).OrderBy(a => a.Rank).ToList();

            var requests = parts.Count > 0
                ? parts.Select(a => (Allocation: (LotAllocation?)a, Quantity: a.Quantity, Lot: (Guid?)a.StockLotId,
                    Key: line.Allocations.Count > 1 ? $"{line.StockSourceKey}-L{a.Rank}" : line.StockSourceKey)).ToList()
                // A line with no allocation at all (no lot tracking on this item) issues as it always did.
                : [(null, line.StockQuantity ?? line.Quantity, line.StockLotId, line.StockSourceKey)];

            Guid? firstTransaction = null;

            foreach (var (allocation, quantity, lot, key) in requests)
            {
                var issue = await context.StockGateway.IssueAsync(
                    new StockIssueRequest(
                        line.InventoryItemId, warehouseId, quantity, key,
                        ReasonCode: "PHARMACY-DISPENSE", StockLotId: lot, LocationId: warehouseLocationId),
                    cancellationToken);

                if (issue.IsFailure)
                {
                    refusal = issue.FirstError;
                    break;
                }

                allocation?.AttachInventoryTransaction(issue.Value);
                firstTransaction ??= issue.Value;
            }

            if (refusal is not null)
                break;

            // The line's own column points at the primary lot's movement, so every reader written
            // before allocations existed still finds a transaction; the per-lot ones are on the rows.
            if (firstTransaction is { } transactionId)
                line.AttachInventoryTransaction(transactionId);

            issuedNow.Add(line);
        }

        // The lot/expiry snapshot is taken after the issue, from the lots the gateway actually drew
        // on, so the traceability on the line matches the ledger rather than the request.
        await DispenseLotStamper.StampAsync(context.DbContext, issuedNow, cancellationToken);

        var now = context.Clock.UtcNow;

        if (issuedNow.Count > 0)
            order.RecordDispensed(issuedNow.Sum(l => l.Quantity), now);

        // Whatever the hold still has after this dispense goes back to the shelf once the order is
        // complete; a partial dispense keeps the remainder held for the next one.
        if (hold is not null && order.IsClosed)
            await context.Reservations.ReleaseForOrderAsync(order, expired: false, cancellationToken);
        else if (hold is not null && issuedNow.Any(l => heldLineIds.Contains(l.Id)))
        {
            var remaining = await context.StockGateway.GetReservationAsync(hold.Id, cancellationToken);
            if (remaining is null || remaining.Status != ReservationStatus.Active)
                order.ClearReservation();
        }

        if (refusal is null)
            dispense.CompleteStockCommit(now, order.Status is PharmacyOrderStatus.Dispensed);
        else
            dispense.MarkStockIssuePending($"{refusal.Code}: {refusal.Message}");

        // The controlled-drug register is posted inside this transaction: a custody record that could
        // lag behind the shelf would be worse than none (spec §22). Only for what moved.
        if (issuedNow.Count > 0)
        {
            var registered = await context.ControlledDrugRegistrar.RecordDispenseAsync(
                dispense.PharmacyLocationId, order.PatientId, order.Id, issuedNow, pharmacistId, checkedByUserId, now, cancellationToken);

            // The custody matrix refused this person for this schedule here (HIS-090). The dispense
            // does not proceed: a controlled movement nobody may account for must not happen.
            if (registered.IsFailure)
                throw new ControlledCustodyRefusedException(registered.FirstError.Message);
        }

        // One chargeable fact per issued line, keyed by the line, so Billing dedupes on source
        // identity rather than guessing (spec §41). Staged in the outbox inside this same transaction.
        foreach (var line in issuedNow)
        {
            dispense.RaiseLineCharged(
                line.Id, line.MedicationConceptId, medicationCodesByProduct.GetValueOrDefault(line.MedicationProductId, string.Empty),
                line.MedicationProductId, line.InventoryItemId, line.Quantity, line.InventoryTransactionId);
        }

        return refusal is null;
    }
}

internal static class DispenseLotStamper
{
    internal static async Task StampAsync(IApplicationDbContext dbContext, IReadOnlyList<DispenseLine> lines, CancellationToken cancellationToken)
    {
        // Every lot the lines touched, allocations included -- a multi-lot line's second lot is only
        // on its allocation rows, and an unstamped allocation is a recall lookup that comes back
        // blank (HIS-106).
        var lotIds = lines
            .SelectMany(l => l.Allocations.Select(a => (Guid?)a.StockLotId).Append(l.StockLotId))
            .Where(id => id is not null)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        if (lotIds.Count == 0)
            return;

        var lots = await dbContext.StockLots.AsNoTracking()
            .Where(l => lotIds.Contains(l.Id))
            .Select(l => new { l.Id, l.LotNumber, l.ExpiryDate })
            .ToDictionaryAsync(l => l.Id, cancellationToken);

        foreach (var line in lines)
        {
            if (line.StockLotId is { } lotId && lots.TryGetValue(lotId, out var lot))
                line.StampLot(lot.LotNumber, lot.ExpiryDate);

            foreach (var allocation in line.Allocations)
            {
                if (lots.TryGetValue(allocation.StockLotId, out var allocated))
                    allocation.StampLot(allocated.LotNumber, allocated.ExpiryDate);
            }
        }
    }
}

// ---- Retry -----------------------------------------------------------------------------------

/// <summary>
/// Sends the unissued lines of a <see cref="DispenseStatus.StockIssuePending"/> dispense to Inventory
/// again (spec §24, §8.1 "prevent duplicate issues on retry through idempotency keys"): the same
/// line keys, the same lots decided at finalize, the same hold. A dispense that is no longer
/// pending is a no-op success -- a second click, or a click after another user's retry, changes
/// nothing. A refusal leaves it pending with the new reason and the attempt counted.
/// </summary>
public sealed record RetryStockIssueCommand(Guid DispenseId) : ICommand<Result<DispenseDto>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:dispensing:dispense";

    public string EntityName => "Dispense";

    public string? EntityId => DispenseId.ToString();
}

public sealed class RetryStockIssueCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IInventoryStockGateway stockGateway,
    IControlledDrugRegistrar controlledDrugRegistrar,
    IPharmacyReservationService reservations,
    ICurrentUserService currentUser,
    IDateTimeProvider clock) : IRequestHandler<RetryStockIssueCommand, Result<DispenseDto>>
{
    public async Task<Result<DispenseDto>> Handle(RetryStockIssueCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } pharmacistId)
            return Result.Failure<DispenseDto>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var dispense = await dbContext.Dispenses.FirstOrDefaultAsync(d => d.Id == request.DispenseId, cancellationToken);

        if (dispense is null)
            return Result.Failure<DispenseDto>(Error.NotFound("Dispense.NotFound", "The requested dispense does not exist."));

        if (!dispense.IsStockIssuePending)
            return await ReadAsync(dispense.Id, cancellationToken);

        var order = await dbContext.PharmacyOrders.FirstOrDefaultAsync(o => o.Id == dispense.PharmacyOrderId, cancellationToken);

        if (order is null)
            return Result.Failure<DispenseDto>(Error.NotFound("PharmacyOrder.NotFound", "The dispense's order does not exist."));

        var location = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.Id == dispense.PharmacyLocationId)
            .Select(l => new { l.WarehouseId, l.WarehouseLocationId })
            .FirstOrDefaultAsync(cancellationToken);

        if (location is null)
            return Result.Failure<DispenseDto>(Error.NotFound("PharmacyLocation.NotFound", "The dispense's location does not exist."));

        var lines = await dbContext.DispenseLines.Where(l => l.DispenseId == dispense.Id).ToListAsync(cancellationToken);

        var productIds = lines.Select(l => l.MedicationProductId).Distinct().ToList();
        var codes = await (
            from product in dbContext.MedicationProducts.AsNoTracking()
            join concept in dbContext.MedicationConcepts.AsNoTracking() on product.MedicationConceptId equals concept.Id
            where productIds.Contains(product.Id)
            select new { product.Id, concept.Code })
            .ToDictionaryAsync(p => p.Id, p => p.Code, cancellationToken);

        // The hold, if the order still has a live one at this warehouse; a line on its item and lot
        // draws from it exactly as the finalize would have.
        var hold = order.StockReservationId is { } reservationId
            ? await stockGateway.GetReservationAsync(reservationId, cancellationToken)
            : null;

        if (hold is not null && (hold.Status != ReservationStatus.Active || hold.WarehouseId != location.WarehouseId))
            hold = null;

        var heldLineIds = hold is null
            ? new HashSet<Guid>()
            : lines.Where(l => l.InventoryTransactionId is null && l.InventoryItemId == hold.ItemId
                               && l.StockLotId == hold.StockLotId && (l.StockQuantity ?? l.Quantity) <= hold.RemainingQuantity)
                .Select(l => l.Id).ToHashSet();

        dispense.BeginStockCommit(clock.UtcNow);

        try
        {
            await StockIssuer.IssueAsync(
                new StockIssuer.Context(dbContext, stockGateway, controlledDrugRegistrar, reservations, clock),
                dispense, order, location.WarehouseId, location.WarehouseLocationId, lines, heldLineIds, hold,
                pharmacistId, dispense.CheckedByUserId, codes, cancellationToken);
        }
        catch (ControlledCustodyRefusedException ex)
        {
            return Result.Failure<DispenseDto>(Error.Forbidden("ControlledAuthorization.NotAuthorized", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await ReadAsync(dispense.Id, cancellationToken);
    }

    private async Task<Result<DispenseDto>> ReadAsync(Guid dispenseId, CancellationToken cancellationToken)
    {
        var dto = (await DispenseReader.BuildAsync(dbContext, dbContext.Dispenses.AsNoTracking().Where(d => d.Id == dispenseId), cancellationToken)).FirstOrDefault();

        return dto is null
            ? Result.Failure<DispenseDto>(Error.NotFound("Dispense.NotFound", "The requested dispense does not exist."))
            : Result.Success(dto);
    }
}

// ---- Reconciliation ----------------------------------------------------------------------------

public enum DispenseIssueDiscrepancyKind
{
    /// <summary>The line carries no Inventory transaction: the dispense is pending, or the record is inconsistent.</summary>
    MissingIssue = 1,

    /// <summary>The Inventory issue's quantity differs from what the line says was dispensed (in stock units).</summary>
    QuantityMismatch = 2,

    /// <summary>The line points at a transaction the ledger does not have.</summary>
    IssueNotFound = 3,
}

public sealed record DispenseIssueDiscrepancyDto(
    Guid DispenseId,
    string DispenseNumber,
    DispenseStatus DispenseStatus,
    DateTimeOffset DispenseCreatedAt,
    DateTimeOffset? FinalizedAt,
    string? StockCommitError,
    Guid PharmacyLocationId,
    string LocationName,
    Guid PatientId,
    string PatientName,
    Guid DispenseLineId,
    Guid MedicationProductId,
    string ProductCode,
    string BrandNameEn,
    string MedicationGenericName,
    decimal DispensedQuantity,
    decimal? DispensedStockQuantity,
    Guid? InventoryTransactionId,
    decimal? IssuedQuantity,
    DispenseIssueDiscrepancyKind Kind);

/// <summary>
/// Dispensed versus issued (spec §8.1 "reconcile Pharmacy dispense quantity against Inventory issue
/// quantity"; HIS-075): every dispense line of a finalized or pending dispense in the window whose
/// Inventory transaction is missing, absent from the ledger, or of a different quantity than the
/// line's stock quantity. Read-only -- what to do about a mismatch is a person's decision.
/// </summary>
public sealed record DispenseIssueReconciliationQuery(
    DateOnly? From = null,
    DateOnly? To = null,
    Guid? PharmacyLocationId = null,
    int Limit = 500) : IQuery<Result<IReadOnlyList<DispenseIssueDiscrepancyDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:dispensing:read";
}

public sealed class DispenseIssueReconciliationQueryValidator : AbstractValidator<DispenseIssueReconciliationQuery>
{
    public DispenseIssueReconciliationQueryValidator()
    {
        RuleFor(x => x.Limit).InclusiveBetween(1, 5000);
        RuleFor(x => x).Must(x => x.From is null || x.To is null || x.From <= x.To).WithMessage("The window's start must not be after its end.");
    }
}

public sealed class DispenseIssueReconciliationQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<DispenseIssueReconciliationQuery, Result<IReadOnlyList<DispenseIssueDiscrepancyDto>>>
{
    public async Task<Result<IReadOnlyList<DispenseIssueDiscrepancyDto>>> Handle(
        DispenseIssueReconciliationQuery request, CancellationToken cancellationToken)
    {
        var dispenses = dbContext.Dispenses.AsNoTracking()
            .Where(d => d.Status == DispenseStatus.Finalized || d.Status == DispenseStatus.PartiallyFinalized
                        || d.Status == DispenseStatus.StockIssuePending || d.Status == DispenseStatus.Reversed);

        if (request.PharmacyLocationId is { } locationId)
            dispenses = dispenses.Where(d => d.PharmacyLocationId == locationId);

        // The window is applied after materializing: SQLite (the test provider) cannot compare a
        // DateTimeOffset in SQL, the same accommodation the pharmacy analytics make.
        var fromAt = request.From is { } from ? new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) : (DateTimeOffset?)null;
        var toAt = request.To is { } to ? new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) : (DateTimeOffset?)null;

        var rows = await (
            from dispense in dispenses
            join line in dbContext.DispenseLines.AsNoTracking() on dispense.Id equals line.DispenseId
            join product in dbContext.MedicationProducts.AsNoTracking() on line.MedicationProductId equals product.Id
            join concept in dbContext.MedicationConcepts.AsNoTracking() on line.MedicationConceptId equals concept.Id
            join location in dbContext.PharmacyLocations.AsNoTracking() on dispense.PharmacyLocationId equals location.Id
            join patient in dbContext.Patients.AsNoTracking() on dispense.PatientId equals patient.Id
            from issue in dbContext.InventoryTransactions.AsNoTracking().Where(t => t.Id == line.InventoryTransactionId).DefaultIfEmpty()
            select new
            {
                dispense.Id, dispense.Number, dispense.Status, dispense.CreatedAt, dispense.FinalizedAt, dispense.StockCommitError,
                dispense.PharmacyLocationId, LocationName = location.NameEn,
                dispense.PatientId, PatientName = patient.Name.FirstName + " " + patient.Name.LastName,
                LineId = line.Id, line.MedicationProductId, ProductCode = product.Code, product.BrandNameEn, concept.GenericNameEn,
                line.Quantity, line.StockQuantity, line.InventoryTransactionId,
                IssuedQuantity = issue != null ? (decimal?)issue.Quantity : null,
                IssueExists = issue != null,
            })
            .ToListAsync(cancellationToken);

        // The comparison is on stock units -- what the ledger moved -- with the dispensing quantity
        // as the fallback for lines written before units were recorded (HIS-071).
        var discrepancies = rows
            .Where(r => (fromAt is null || r.CreatedAt >= fromAt) && (toAt is null || r.CreatedAt < toAt))
            .Select(r =>
            {
                var expected = r.StockQuantity ?? r.Quantity;
                DispenseIssueDiscrepancyKind? kind =
                    r.InventoryTransactionId is null ? DispenseIssueDiscrepancyKind.MissingIssue
                    : !r.IssueExists ? DispenseIssueDiscrepancyKind.IssueNotFound
                    : r.IssuedQuantity != expected ? DispenseIssueDiscrepancyKind.QuantityMismatch
                    : null;

                return kind is null
                    ? null
                    : new DispenseIssueDiscrepancyDto(
                        r.Id, r.Number, r.Status, r.CreatedAt, r.FinalizedAt, r.StockCommitError,
                        r.PharmacyLocationId, r.LocationName, r.PatientId, r.PatientName,
                        r.LineId, r.MedicationProductId, r.ProductCode, r.BrandNameEn, r.GenericNameEn,
                        r.Quantity, r.StockQuantity, r.InventoryTransactionId, r.IssuedQuantity, kind.Value);
            })
            .Where(d => d is not null)
            .Select(d => d!)
            .OrderByDescending(d => d.DispenseCreatedAt)
            .Take(request.Limit)
            .ToList();

        return Result.Success<IReadOnlyList<DispenseIssueDiscrepancyDto>>(discrepancies);
    }
}
