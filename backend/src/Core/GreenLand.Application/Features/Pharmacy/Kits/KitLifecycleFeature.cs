using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Pharmacy.Kits;

// ---- Assemble and seal ---------------------------------------------------------------------------

public sealed record AssembleKitCommand(
    Guid KitTemplateId,
    string Code,
    string SealNumber,
    Guid? KitInstanceId = null,
    Guid? WardId = null,
    string? LocationNote = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:kits:assemble";

    public string EntityName => "MedicationKit";
}

public sealed class AssembleKitCommandValidator : AbstractValidator<AssembleKitCommand>
{
    public AssembleKitCommandValidator()
    {
        RuleFor(x => x.KitTemplateId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.SealNumber).NotEmpty().MaximumLength(32);
    }
}

/// <summary>
/// Fills a cart or kit and seals it (spec §38).
///
/// **The stock really leaves the shelf.** Each shortfall against the template is issued out of the
/// owning pharmacy's warehouse FEFO, lot by lot, through <see cref="IInventoryStockGateway"/>. That
/// is what makes a sealed cart honest: the ledger says those units are no longer available to
/// dispense, and the kit's component rows say exactly which lots are sitting on the ward.
///
/// Refilling an opened kit is the same command: what stayed inside is counted, and only the
/// difference is issued.
/// </summary>
public sealed class AssembleKitCommandHandler(
    IApplicationDbContext dbContext,
    IInventoryStockGateway stockGateway,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUserService,
    IDateTimeProvider clock)
    : IRequestHandler<AssembleKitCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AssembleKitCommand request, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Validation("Kit.NoUser", "A kit must be assembled by a signed-in user."));

        var template = await dbContext.MedicationKitTemplates.AsNoTracking()
            .Include(t => t.Lines)
            .FirstOrDefaultAsync(t => t.Id == request.KitTemplateId, cancellationToken);

        if (template is null)
            return Result.Failure<Guid>(Error.NotFound("Kit.TemplateNotFound", "That kit template no longer exists."));

        if (!template.IsActive)
            return Result.Failure<Guid>(Error.Validation("Kit.TemplateInactive", "That kit template is not active."));

        var pharmacy = await dbContext.PharmacyLocations.AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == template.PharmacyLocationId, cancellationToken);

        if (pharmacy is null)
            return Result.Failure<Guid>(Error.NotFound("PharmacyLocation.NotFound", "The owning pharmacy no longer exists."));

        var kit = request.KitInstanceId is { } kitId
            ? await dbContext.MedicationKits.Include(k => k.Components).FirstOrDefaultAsync(k => k.Id == kitId, cancellationToken)
            : null;

        if (request.KitInstanceId is not null && kit is null)
            return Result.Failure<Guid>(Error.NotFound("Kit.NotFound", "That kit no longer exists."));

        if (kit is null)
        {
            var duplicate = await dbContext.MedicationKits.AsNoTracking()
                .AnyAsync(k => k.Code == request.Code.Trim().ToUpperInvariant() && k.IsActive, cancellationToken);

            if (duplicate)
                return Result.Failure<Guid>(Error.Conflict("Kit.DuplicateCode", "A kit with that code already exists."));

            kit = MedicationKit.Create(template.Id, request.Code, template.PharmacyLocationId, request.WardId, request.LocationNote);
            dbContext.MedicationKits.Add(kit);
        }
        else if (kit.IsSealed)
        {
            return Result.Failure<Guid>(Error.Validation(
                "Kit.AlreadySealed", "Break the seal before refilling this kit."));
        }
        else
        {
            kit.MoveTo(request.WardId ?? kit.WardId, request.LocationNote ?? kit.LocationNote);
        }

        var asOf = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        foreach (var line in template.Lines.Where(l => l.IsActive))
        {
            // What is already in the kit counts towards the template; only the gap is issued.
            var present = kit.Components
                .Where(c => c.MedicationProductId == line.MedicationProductId)
                .Sum(c => c.RemainingQuantity);

            var shortfall = line.Quantity - present;

            if (shortfall <= 0)
                continue;

            var lots = await stockGateway.GetEligibleLotsAsync(line.InventoryItemId, pharmacy.WarehouseId, asOf, cancellationToken);
            var remaining = shortfall;

            foreach (var lot in lots)
            {
                if (remaining <= 0)
                    break;

                var take = Math.Min(remaining, lot.AvailableQuantity);

                if (take <= 0)
                    continue;

                var issue = await stockGateway.IssueAsync(
                    new StockIssueRequest(
                        line.InventoryItemId,
                        pharmacy.WarehouseId,
                        take,
                        // Stable per kit, the cycle this assembly is filling, and the lot, so a
                        // retried assembly does not issue twice. It has to be the cycle being filled
                        // (CycleCount + 1, since Seal increments afterwards): keying on the current
                        // count would make a refill reuse the previous cycle's key, and the gateway
                        // would hand back the old transaction instead of issuing the stock.
                        $"KIT-{kit.Id:N}-{kit.CycleCount + 1}-{lot.StockLotId:N}",
                        "KIT_ASSEMBLY",
                        lot.StockLotId,
                        pharmacy.WarehouseLocationId),
                    cancellationToken);

                if (issue.IsFailure)
                    return Result.Failure<Guid>(issue.FirstError);

                var component = kit.AddComponent(
                    line.MedicationProductId, line.InventoryItemId, take, lot.StockLotId, lot.LotNumber,
                    lot.ExpiryDate, issue.Value, line.RequiresWitness);

                // Ids are assigned in the entity, so a child added to an ALREADY-TRACKED parent is
                // inferred as Modified, not Added -- EF sees a set key and assumes the row exists.
                // On a refill that becomes an UPDATE against a row that was never inserted. Adding
                // it explicitly states the intent; on a new kit the parent is Added and this is a
                // no-op.
                dbContext.MedicationKitComponents.Add(component);

                remaining -= take;
            }

            if (remaining > 0)
            {
                return Result.Failure<Guid>(Error.Conflict(
                    "Kit.InsufficientStock",
                    $"The pharmacy cannot complete this kit: {remaining} short of one of its contents. "
                    + "A kit sealed with a gap is worse than one that is late."));
            }
        }

        try
        {
            kit.Seal(request.SealNumber, userId, clock.UtcNow);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Kit.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Kit.Invalid", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(kit.Id);
    }
}

// ---- Break the seal ------------------------------------------------------------------------------

public sealed record BreakKitSealCommand(
    Guid KitInstanceId,
    Guid? PatientId = null,
    Guid? EncounterId = null,
    string? ProcedureReference = null,
    string? Reason = null) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:kits:use";

    public string EntityName => "MedicationKit";

    public string? EntityId => KitInstanceId.ToString();
}

/// <summary>
/// Opens a sealed unit (spec §38: "after use, broken seal or expiry, the kit enters replenishment").
/// Who opened it, when, and for whom is the record; an emergency cart opened without one is how
/// controlled stock goes missing.
/// </summary>
public sealed class BreakKitSealCommandHandler(
    IApplicationDbContext dbContext,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUserService,
    IDateTimeProvider clock)
    : IRequestHandler<BreakKitSealCommand, Result>
{
    public async Task<Result> Handle(BreakKitSealCommand request, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } userId)
            return Result.Failure(Error.Validation("Kit.NoUser", "Breaking a seal must be recorded by a signed-in user."));

        var kit = await dbContext.MedicationKits.FirstOrDefaultAsync(k => k.Id == request.KitInstanceId, cancellationToken);

        if (kit is null)
            return Result.Failure(Error.NotFound("Kit.NotFound", "That kit no longer exists."));

        try
        {
            kit.BreakSeal(userId, clock.UtcNow, request.PatientId, request.EncounterId, request.ProcedureReference, request.Reason);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("Kit.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("Kit.NotSealed", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Reconcile -----------------------------------------------------------------------------------

public sealed record KitComponentOutcomeInput(Guid ComponentId, decimal UsedQuantity, decimal ReturnedQuantity);

public sealed record ReconcileKitCommand(
    Guid KitInstanceId,
    IReadOnlyList<KitComponentOutcomeInput> Components,
    Guid? WitnessUserId = null,
    string? Notes = null) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:kits:use";

    public string EntityName => "MedicationKit";

    public string? EntityId => KitInstanceId.ToString();
}

public sealed class ReconcileKitCommandValidator : AbstractValidator<ReconcileKitCommand>
{
    public ReconcileKitCommandValidator()
    {
        RuleFor(x => x.KitInstanceId).NotEmpty();
        RuleForEach(x => x.Components).ChildRules(component =>
        {
            component.RuleFor(c => c.ComponentId).NotEmpty();
            component.RuleFor(c => c.UsedQuantity).GreaterThanOrEqualTo(0);
            component.RuleFor(c => c.ReturnedQuantity).GreaterThanOrEqualTo(0);
        });
    }
}

/// <summary>
/// The post-case count (spec §14, §38). Per component: what the patient got, and what came back.
///
/// **What came back goes back on the shelf** through an Inventory return, so the ledger stops saying
/// those units are in a cart on a ward. **What was used stays issued** — it left stock when the kit
/// was assembled and it is not coming back — and the controlled lines are posted to the register
/// against the patient, which is what links OR consumption to the case. A kit holding controlled or
/// high-alert stock cannot be counted by one person alone.
/// </summary>
public sealed class ReconcileKitCommandHandler(
    IApplicationDbContext dbContext,
    IInventoryStockGateway stockGateway,
    IControlledDrugRegistrar controlledDrugRegistrar,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUserService,
    IDateTimeProvider clock,
    ILogger<ReconcileKitCommandHandler> logger)
    : IRequestHandler<ReconcileKitCommand, Result>
{
    public async Task<Result> Handle(ReconcileKitCommand request, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } userId)
            return Result.Failure(Error.Validation("Kit.NoUser", "A reconciliation must be recorded by a signed-in user."));

        var kit = await dbContext.MedicationKits
            .Include(k => k.Components)
            .FirstOrDefaultAsync(k => k.Id == request.KitInstanceId, cancellationToken);

        if (kit is null)
            return Result.Failure(Error.NotFound("Kit.NotFound", "That kit no longer exists."));

        var pharmacy = await dbContext.PharmacyLocations.AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == kit.PharmacyLocationId, cancellationToken);

        if (pharmacy is null)
            return Result.Failure(Error.NotFound("PharmacyLocation.NotFound", "The owning pharmacy no longer exists."));

        try
        {
            foreach (var input in request.Components)
            {
                var component = kit.Components.FirstOrDefault(c => c.Id == input.ComponentId);

                if (component is null)
                    return Result.Failure(Error.Validation("Kit.UnknownComponent", "One of those components is not in this kit."));

                component.RecordOutcome(input.UsedQuantity, input.ReturnedQuantity);
            }

            kit.Reconcile(userId, request.WitnessUserId, clock.UtcNow);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("Kit.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("Kit.ReconciliationRefused", ex.Message));
        }

        // Unused stock goes back to the shelf it came from.
        foreach (var component in kit.Components.Where(c => c.ReturnedQuantity > 0))
        {
            var result = await stockGateway.ReturnAsync(
                new StockReturnRequest(
                    component.InventoryItemId,
                    pharmacy.WarehouseId,
                    component.ReturnedQuantity,
                    $"KIT-RET-{kit.Id:N}-{kit.CycleCount}-{component.Id:N}",
                    "KIT_RECONCILIATION",
                    component.StockLotId,
                    pharmacy.WarehouseLocationId),
                cancellationToken);

            if (result.IsFailure)
            {
                // The count stands either way -- it is the clinical record of what happened in the
                // case. What failed is the shelf movement, and saying so beats losing the count.
                logger.LogWarning(
                    "Kit {KitCode}: {Quantity} of lot {LotNumber} could not be returned to stock: {Code} {Message}",
                    kit.Code, component.ReturnedQuantity, component.LotNumber, result.FirstError.Code, result.FirstError.Message);
            }
        }

        var used = kit.Components.Where(c => c.UsedQuantity > 0).ToList();

        if (used.Count > 0)
        {
            var registered = await controlledDrugRegistrar.RecordKitConsumptionAsync(
                kit.PharmacyLocationId,
                kit.PatientId,
                kit.ProcedureReference,
                used,
                userId,
                request.WitnessUserId,
                clock.UtcNow,
                cancellationToken);

            if (registered.IsFailure)
                return Result.Failure<Guid>(registered.FirstError);
        }

        kit.ClearConsumedComponents();

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Expiry sweep --------------------------------------------------------------------------------

/// <summary>
/// Flags sealed units whose soonest component expiry falls inside the template's warning window
/// (spec §38). A cart nobody opens for a year is exactly the one whose adrenaline quietly expires,
/// so this is the only thing that will notice.
///
/// It notifies; it does not open anything. Breaking a seal is a person's decision.
/// </summary>
public sealed class KitExpirySweepJob(
    IApplicationDbContext dbContext,
    IDateTimeProvider clock,
    ILogger<KitExpirySweepJob> logger)
{
    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            var kits = await dbContext.MedicationKits.AsNoTracking()
                .Include(k => k.Components)
                .Where(k => k.IsActive && k.Status == MedicationKitStatus.Sealed && k.EarliestComponentExpiry != null)
                .ToListAsync(cancellationToken);

            if (kits.Count == 0)
                return 0;

            var templateIds = kits.Select(k => k.KitTemplateId).Distinct().ToList();
            var windows = await dbContext.MedicationKitTemplates.AsNoTracking()
                .Where(t => templateIds.Contains(t.Id))
                .ToDictionaryAsync(t => t.Id, t => t.ExpiryWarningDays, cancellationToken);

            var asOf = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

            var expiring = kits
                .Where(k => k.IsExpiringWithin(windows.GetValueOrDefault(k.KitTemplateId, MedicationKitTemplate.DefaultExpiryWarningDays), asOf))
                .ToList();

            foreach (var kit in expiring)
            {
                logger.LogWarning(
                    "Kit {KitCode} (seal {SealNumber}) holds stock expiring {Expiry}; it needs replenishment.",
                    kit.Code, kit.SealNumber, kit.EarliestComponentExpiry);
            }

            return expiring.Count;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "The kit expiry sweep failed.");

            return 0;
        }
    }
}
