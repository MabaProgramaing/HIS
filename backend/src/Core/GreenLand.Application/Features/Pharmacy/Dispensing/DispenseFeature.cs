using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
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
    Guid? ReversalOfDispenseId,
    DateTimeOffset? ReversedAt,
    Guid? ReversedByUserId,
    string? ReversedByName,
    Guid? ReversalWitnessUserId,
    string? ReversalWitnessName,
    string? ReversalReason,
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
            d.ReversalOfDispenseId,
            d.ReversedAt,
            d.ReversedByUserId,
            d.ReversedByUserId is { } reversedBy ? users.GetValueOrDefault(reversedBy) : null,
            d.ReversalWitnessUserId,
            d.ReversalWitnessUserId is { } reversalWitness ? users.GetValueOrDefault(reversalWitness) : null,
            d.ReversalReason,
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
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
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
    IPharmacyReservationService reservations) : IRequestHandler<FinalizeDispenseCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(FinalizeDispenseCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } pharmacistId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var order = await dbContext.PharmacyOrders.FirstOrDefaultAsync(o => o.Id == request.PharmacyOrderId, cancellationToken);

        if (order is null)
            return Result.Failure<Guid>(Error.NotFound("PharmacyOrder.NotFound", "The requested pharmacy order does not exist."));

        var guard = await CheckOrderIsDispensableAsync(order, request, cancellationToken);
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

        var number = await documentNumberGenerator.GenerateAsync("DISP", cancellationToken);

        Dispense dispense;

        try
        {
            dispense = Dispense.Create(
                number, order.Id, order.PatientId, order.EncounterId, request.PharmacyLocationId,
                pharmacistId, request.CheckedByUserId, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Dispense.InvalidRequest", ex.Message));
        }

        await unitOfWork.Repository<Dispense>().AddAsync(dispense, cancellationToken);

        var lines = new List<DispenseLine>();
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

            var lotDecision = drawsOnHold
                ? Result.Success(new LotDecision(hold!.StockLotId ?? Guid.Empty, IsOverride: false))
                : await DecideLotAsync(product.Id, request.PharmacyLocationId, order.Id, input, cancellationToken);
            if (lotDecision.IsFailure)
                return Result.Failure<Guid>(lotDecision.FirstError);

            var line = DispenseLine.Create(
                dispense.Id,
                product.MedicationConceptId,
                product.Id,
                product.InventoryItemId,
                dispensingQuantity.Value,
                lotDecision.Value.StockLotId == Guid.Empty ? null : lotDecision.Value.StockLotId,
                isLotOverride: lotDecision.Value.IsOverride,
                lotOverrideReasonItemId: lotDecision.Value.IsOverride ? input.LotOverrideReasonItemId : null,
                lotOverrideComment: lotDecision.Value.IsOverride ? input.LotOverrideComment : null,
                substitutedForMedicationConceptId: isSubstitution ? order.MedicationConceptId : null,
                substitutionType: isSubstitution ? alternativeTypes.GetValueOrDefault(product.MedicationConceptId) : null,
                substitutionReasonItemId: isSubstitution ? input.SubstitutionReasonItemId : null,
                substitutionApprovedByUserId: isSubstitution ? input.SubstitutionApprovedByUserId : null);

            line.SetUnits(profile.Value.DefaultUnitOfMeasureId, stockQuantity.Value);
            lines.Add(line);

            if (drawsOnHold)
                heldLineIds.Add(line.Id);
        }

        dispense.BeginStockCommit();

        foreach (var line in lines)
        {
            // Held stock is converted straight out of the Reserved bucket (idempotent on the line's
            // source key, so a retried finalize reconciles to the issue already posted); anything
            // else is an ordinary issue from the shelf.
            var issue = heldLineIds.Contains(line.Id) && hold is not null
                ? await stockGateway.ConvertReservationToIssueAsync(
                    new ReservationIssueRequest(hold.Id, line.StockQuantity ?? line.Quantity, line.StockSourceKey, ReasonCode: "PHARMACY-DISPENSE"),
                    cancellationToken)
                : await stockGateway.IssueAsync(
                    new StockIssueRequest(
                        line.InventoryItemId,
                        location.WarehouseId,
                        line.StockQuantity ?? line.Quantity,
                        line.StockSourceKey,
                        ReasonCode: "PHARMACY-DISPENSE",
                        StockLotId: line.StockLotId,
                        LocationId: location.WarehouseLocationId),
                    cancellationToken);

            // Failing the whole command rolls the transaction back, so no line, no partial issue and
            // no order-quantity change survives a stock refusal (spec §24, §51).
            if (issue.IsFailure)
                return Result.Failure<Guid>(issue.FirstError);

            line.AttachInventoryTransaction(issue.Value);
        }

        // The lot/expiry snapshot is taken after the issue, from the lots the gateway actually drew
        // on, so the traceability on the line matches the ledger rather than the request.
        await StampLotDetailsAsync(lines, cancellationToken);

        dbContext.DispenseLines.AddRange(lines);

        var totalQuantity = lines.Sum(l => l.Quantity);
        order.RecordDispensed(totalQuantity, clock.UtcNow);

        // Whatever the hold still has after this dispense goes back to the shelf once the order is
        // complete; a partial dispense keeps the remainder held for the next one.
        if (hold is not null && order.IsClosed)
            await reservations.ReleaseForOrderAsync(order, expired: false, cancellationToken);
        else if (hold is not null && heldLineIds.Count > 0)
        {
            var remaining = await stockGateway.GetReservationAsync(hold.Id, cancellationToken);
            if (remaining is null || remaining.Status != ReservationStatus.Active)
                order.ClearReservation();
        }

        dispense.CompleteStockCommit(clock.UtcNow, order.Status is PharmacyOrderStatus.Dispensed);

        // The controlled-drug register is posted inside this transaction: a custody record that could
        // lag behind the shelf would be worse than none (spec §22).
        await controlledDrugRegistrar.RecordDispenseAsync(
            request.PharmacyLocationId, order.PatientId, order.Id, lines,
            pharmacistId, request.CheckedByUserId, clock.UtcNow, cancellationToken);

        // One chargeable fact per line, keyed by the line, so Billing dedupes on source identity
        // rather than guessing (spec §41). Staged in the outbox inside this same transaction.
        foreach (var line in lines)
        {
            var product = products[line.MedicationProductId];
            dispense.RaiseLineCharged(
                line.Id, line.MedicationConceptId, product.MedicationCode, line.MedicationProductId,
                line.InventoryItemId, line.Quantity, line.InventoryTransactionId);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(dispense.Id);
    }

    private async Task<Error?> CheckOrderIsDispensableAsync(
        PharmacyOrder order, FinalizeDispenseCommand request, CancellationToken cancellationToken)
    {
        if (!order.AllowsDispensing)
        {
            return Error.Conflict(
                "Dispense.OrderNotReady",
                $"An order in status '{order.Status}' cannot be dispensed against.");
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

        var requestedTotal = request.Lines.Sum(l => l.Quantity);

        if (order.RemainingQuantity is { } remaining && requestedTotal > remaining)
        {
            return Error.Conflict(
                "Dispense.ExceedsRemaining",
                $"This order has {remaining} remaining; {requestedTotal} was requested.");
        }

        return null;
    }

    private sealed record LotDecision(Guid StockLotId, bool IsOverride);

    /// <summary>
    /// Turns the pharmacist's lot input into the lot that will be issued (spec §10). No lot named:
    /// the suggestion, or a refusal when the medication requires an explicit lot or nothing is
    /// eligible. A lot named: it must be a candidate (available, not recalled, not expired); if the
    /// shelf-life rule blocks it the policy must allow that override; if it is not the suggestion the
    /// policy must allow lot overrides; either way a coded reason is required.
    /// </summary>
    private async Task<Result<LotDecision>> DecideLotAsync(
        Guid productId, Guid locationId, Guid orderId, DispenseLineInput input, CancellationToken cancellationToken)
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

            return suggestions.SuggestedStockLotId is { } suggested
                ? Result.Success(new LotDecision(suggested, IsOverride: false))
                : Result.Failure<LotDecision>(Error.Validation(
                    "Dispense.NoEligibleLot",
                    $"No lot at this location keeps {suggestions.RequiredShelfLifeDays} days of shelf life for this order; choose a lot with a reason if policy allows, or transfer stock."));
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

        return Result.Success(new LotDecision(chosen.StockLotId, isOverride));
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

            // High-alert, controlled and hazardous medications need a second pharmacist to check the
            // dispense before it leaves (spec §21, §22, §35). The entity already refuses a self-check,
            // so requiring the field here is the whole rule.
            if ((product.IsHighAlert || product.IsControlled || product.IsHazardous) && request.CheckedByUserId is null)
            {
                return Result.Failure<Dictionary<Guid, ProductRow>>(Error.Validation(
                    "Dispense.DoubleCheckRequired",
                    "This medication requires an independent double check by a second pharmacist."));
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

        // A therapeutic interchange crosses molecules, so the relationship usually demands the
        // prescriber's agreement -- and the governance row, not this code, decides that.
        if (alternative.RequiresPrescriberApproval && input.SubstitutionApprovedByUserId is null)
        {
            return Error.Conflict(
                "Dispense.SubstitutionApprovalRequired",
                "This substitution requires the prescriber's agreement before it can be dispensed.");
        }

        return null;
    }

    private async Task StampLotDetailsAsync(List<DispenseLine> lines, CancellationToken cancellationToken)
    {
        var lotIds = lines.Where(l => l.StockLotId is not null).Select(l => l.StockLotId!.Value).Distinct().ToList();

        if (lotIds.Count == 0)
            return;

        var lots = await dbContext.StockLots.AsNoTracking()
            .Where(l => lotIds.Contains(l.Id))
            .Select(l => new { l.Id, l.LotNumber, l.ExpiryDate })
            .ToListAsync(cancellationToken);

        foreach (var line in lines.Where(l => l.StockLotId is not null))
        {
            var lot = lots.FirstOrDefault(l => l.Id == line.StockLotId);
            if (lot is not null)
                line.StampLot(lot.LotNumber, lot.ExpiryDate);
        }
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
