using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.ControlledDrugs;

// ---- The destruction chain of custody (spec §22; HIS-090) ---------------------------------------
//
// Shelf → collected → held in the destruction store → destroyed, with a witness at each end. The
// three states exist because the custody gap between them is real: stock collected for destruction
// has left the working shelf and has not yet been destroyed, and if nothing names that state the
// quantity is either still counted where it no longer is, or already written off while it is still
// in the building.
//
// Collection is what moves the stock in Inventory, not destruction. The moment it leaves the shelf
// it stops being dispensable, and Inventory's quarantine is exactly "stock nobody should use that
// still exists". The physical write-off stays Inventory's own disposal command: undoing a pharmacy
// decision should not be something pharmacy can do to the ledger by itself.

public sealed record ControlledDestructionDto(
    Guid Id,
    Guid PharmacyLocationId,
    string? PharmacyLocationName,
    Guid MedicationConceptId,
    string MedicationName,
    Guid MedicationProductId,
    Guid? StockLotId,
    decimal Quantity,
    ControlledDestructionStatus Status,
    DateTimeOffset CollectedAt,
    Guid CollectedByUserId,
    string CollectedByName,
    Guid CollectionWitnessUserId,
    string CollectionWitnessName,
    DateTimeOffset? HeldAt,
    string? DestructionStoreReference,
    DateTimeOffset? DestroyedAt,
    Guid? DestroyedByUserId,
    string? DestroyedByName,
    Guid? DestructionWitnessUserId,
    string? DestructionWitnessName,
    Guid? MethodItemId,
    string? MethodName,
    string? CertificateReference,
    bool IsWitnessedEndToEnd,
    string? Notes);

public sealed record ControlledDestructionsQuery(
    Guid? PharmacyLocationId = null,
    ControlledDestructionStatus? Status = null)
    : IQuery<Result<IReadOnlyList<ControlledDestructionDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:controlled:read";
}

public sealed class ControlledDestructionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ControlledDestructionsQuery, Result<IReadOnlyList<ControlledDestructionDto>>>
{
    public async Task<Result<IReadOnlyList<ControlledDestructionDto>>> Handle(
        ControlledDestructionsQuery request, CancellationToken cancellationToken)
    {
        var rows = await dbContext.ControlledDestructions.AsNoTracking()
            .Where(d => request.PharmacyLocationId == null || d.PharmacyLocationId == request.PharmacyLocationId)
            .Where(d => request.Status == null || d.Status == request.Status)
            .Select(d => new ControlledDestructionDto(
                d.Id,
                d.PharmacyLocationId,
                dbContext.PharmacyLocations.Where(l => l.Id == d.PharmacyLocationId).Select(l => l.NameEn).FirstOrDefault(),
                d.MedicationConceptId,
                dbContext.MedicationConcepts.Where(c => c.Id == d.MedicationConceptId).Select(c => c.GenericNameEn).FirstOrDefault() ?? string.Empty,
                d.MedicationProductId,
                d.StockLotId,
                d.Quantity,
                d.Status,
                d.CollectedAt,
                d.CollectedByUserId,
                dbContext.AppUsers.Where(u => u.Id == d.CollectedByUserId).Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault() ?? string.Empty,
                d.CollectionWitnessUserId,
                dbContext.AppUsers.Where(u => u.Id == d.CollectionWitnessUserId).Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault() ?? string.Empty,
                d.HeldAt,
                d.DestructionStoreReference,
                d.DestroyedAt,
                d.DestroyedByUserId,
                dbContext.AppUsers.Where(u => u.Id == d.DestroyedByUserId).Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
                d.DestructionWitnessUserId,
                dbContext.AppUsers.Where(u => u.Id == d.DestructionWitnessUserId).Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
                d.MethodItemId,
                dbContext.ClinicalCatalogItems.Where(i => i.Id == d.MethodItemId).Select(i => i.NameEn).FirstOrDefault(),
                d.CertificateReference,
                d.IsWitnessedEndToEnd,
                d.Notes))
            .ToListAsync(cancellationToken);

        // Materialised before ordering: SQLite cannot ORDER BY a DateTimeOffset.
        return Result.Success<IReadOnlyList<ControlledDestructionDto>>(
            rows.OrderByDescending(d => d.CollectedAt).ToList());
    }
}

/// <summary>
/// Takes a controlled quantity off the shelf for destruction, witnessed (spec §22). The register
/// entry is a transfer out, not a destruction: nothing has been destroyed yet, and an entry that
/// said so would be the record saying a thing happened before it did.
/// </summary>
public sealed record CollectForDestructionCommand(
    Guid PharmacyLocationId,
    Guid MedicationProductId,
    decimal Quantity,
    Guid WitnessUserId,
    Guid ReasonItemId,
    Guid? StockLotId = null,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:controlled:destroy";

    public string EntityName => "ControlledDestruction";

    public string? EntityId => MedicationProductId.ToString();

    public string? Summary => $"Collected {Quantity} of product {MedicationProductId} for controlled destruction";
}

public sealed class CollectForDestructionCommandValidator : AbstractValidator<CollectForDestructionCommand>
{
    public CollectForDestructionCommandValidator()
    {
        RuleFor(x => x.PharmacyLocationId).NotEmpty();
        RuleFor(x => x.MedicationProductId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.WitnessUserId).NotEmpty();
        RuleFor(x => x.ReasonItemId).NotEmpty()
            .WithMessage("Destroying a controlled drug needs a coded reason, not a note.");
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public sealed class CollectForDestructionCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider clock,
    IInventoryStockGateway stockGateway)
    : IRequestHandler<CollectForDestructionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CollectForDestructionCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var product = await dbContext.MedicationProducts.AsNoTracking()
            .Where(p => p.Id == request.MedicationProductId)
            .Select(p => new { p.Id, p.MedicationConceptId, p.InventoryItemId })
            .FirstOrDefaultAsync(cancellationToken);

        if (product is null)
            return Result.Failure<Guid>(Error.NotFound("MedicationProduct.NotFound", "The product does not exist."));

        var location = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.Id == request.PharmacyLocationId && l.IsActive)
            .Select(l => new { l.Id, l.WarehouseId, l.WarehouseLocationId })
            .FirstOrDefaultAsync(cancellationToken);

        if (location is null)
            return Result.Failure<Guid>(Error.Validation("Dispense.InvalidLocation", "The selected pharmacy location is not active."));

        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var schedule = await ControlledAuthorizationGate.ScheduleOfAsync(dbContext, product.MedicationConceptId, cancellationToken);

        if (!await ControlledAuthorizationGate.IsAuthorizedAsync(
                dbContext, userId, request.PharmacyLocationId, schedule, today, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Forbidden(
                "ControlledAuthorization.NotAuthorized",
                "You are not authorized for controlled drugs of this schedule at this location."));
        }

        ControlledDestruction destruction;

        try
        {
            destruction = ControlledDestruction.Collect(
                request.PharmacyLocationId, product.MedicationConceptId, product.Id, request.Quantity,
                clock.UtcNow, userId, request.WitnessUserId, request.StockLotId, request.ReasonItemId, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("ControlledDestruction.Invalid", ex.Message));
        }

        // Off the dispensable shelf the moment it is collected, into Inventory's own quarantine --
        // the quantity still exists and nobody may use it, which is exactly this state.
        var movement = await stockGateway.QuarantineAsync(
            new StockQuarantineRequest(
                product.InventoryItemId, location.WarehouseId, request.Quantity,
                ReasonCode: "CONTROLLED-DESTRUCTION",
                StockLotId: request.StockLotId,
                LocationId: location.WarehouseLocationId),
            cancellationToken);

        if (movement.IsFailure)
            return Result.Failure<Guid>(movement.FirstError);

        var entry = ControlledDrugRegisterEntry.Create(
            request.PharmacyLocationId,
            product.MedicationConceptId,
            product.Id,
            ControlledRegisterEntryType.TransferOut,
            request.Quantity,
            clock.UtcNow,
            userId,
            request.StockLotId,
            witnessUserId: request.WitnessUserId,
            inventoryTransactionId: movement.Value == Guid.Empty ? null : movement.Value,
            reasonItemId: request.ReasonItemId,
            notes: "Collected for destruction");

        dbContext.ControlledDrugRegisterEntries.Add(entry);
        destruction.AttachCollectionEntry(entry.Id);

        await unitOfWork.Repository<ControlledDestruction>().AddAsync(destruction, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(destruction.Id);
    }
}

/// <summary>Moves a collected quantity into the destruction store, under its own custody (spec §22).</summary>
public sealed record HoldForDestructionCommand(Guid Id, string? DestructionStoreReference = null)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:controlled:destroy";

    public string EntityName => "ControlledDestruction";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Controlled destruction {Id} moved to the destruction store";
}

public sealed class HoldForDestructionCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<HoldForDestructionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(HoldForDestructionCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var destruction = await dbContext.ControlledDestructions.FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);

        if (destruction is null)
            return Result.Failure<Guid>(Error.NotFound("ControlledDestruction.NotFound", "The record does not exist."));

        try
        {
            destruction.MoveToStore(clock.UtcNow, userId, request.DestructionStoreReference);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("ControlledDestruction.WrongStatus", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(destruction.Id);
    }
}

/// <summary>
/// Records the destruction itself (spec §22): a second witness who watched it happen, the method,
/// and the certificate. The register entry is the destruction; the quantity already left dispensable
/// stock when it was collected.
/// </summary>
public sealed record DestroyControlledStockCommand(
    Guid Id,
    Guid WitnessUserId,
    Guid? MethodItemId = null,
    string? CertificateReference = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:controlled:destroy";

    public string EntityName => "ControlledDestruction";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Controlled destruction {Id} carried out, witnessed by {WitnessUserId}";
}

public sealed class DestroyControlledStockCommandValidator : AbstractValidator<DestroyControlledStockCommand>
{
    public DestroyControlledStockCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.WitnessUserId).NotEmpty();
        RuleFor(x => x.CertificateReference).MaximumLength(200);
    }
}

public sealed class DestroyControlledStockCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock,
    IInventoryStockGateway stockGateway)
    : IRequestHandler<DestroyControlledStockCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(DestroyControlledStockCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var destruction = await dbContext.ControlledDestructions.FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);

        if (destruction is null)
            return Result.Failure<Guid>(Error.NotFound("ControlledDestruction.NotFound", "The record does not exist."));

        // Two witnesses, not one signature twice. A single person who collected a drug and later
        // says it was destroyed is exactly the gap the chain exists to close.
        if (request.WitnessUserId == destruction.CollectedByUserId)
        {
            return Result.Failure<Guid>(Error.Validation(
                "ControlledDestruction.WitnessIsCollector",
                "The destruction witness cannot be the person who collected the stock."));
        }

        // The other half of the same rule, which until HIS-151 was stated in a comment on the entity and
        // enforced by nothing: one person could witness the collection AND the destruction, and the chain
        // reported itself complete. The aggregate now refuses this too -- this check is here so the API
        // answers with a code a caller can act on rather than the generic "Invalid" the catch below
        // produces.
        if (request.WitnessUserId == destruction.CollectionWitnessUserId)
        {
            return Result.Failure<Guid>(Error.Validation(
                "ControlledDestruction.WitnessIsCollectionWitness",
                "The destruction witness cannot be the person who witnessed the collection."));
        }

        try
        {
            destruction.Destroy(clock.UtcNow, userId, request.WitnessUserId, request.MethodItemId, request.CertificateReference);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("ControlledDestruction.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("ControlledDestruction.WrongStatus", ex.Message));
        }

        ControlledDrugRegisterEntry entry;

        try
        {
            entry = ControlledDrugRegisterEntry.Create(
                destruction.PharmacyLocationId,
                destruction.MedicationConceptId,
                destruction.MedicationProductId,
                ControlledRegisterEntryType.Destruction,
                destruction.Quantity,
                clock.UtcNow,
                userId,
                destruction.StockLotId,
                witnessUserId: request.WitnessUserId,
                reasonItemId: destruction.ReasonItemId,
                notes: destruction.CertificateReference is null
                    ? "Destroyed"
                    : $"Destroyed; certificate {destruction.CertificateReference}");
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("ControlledRegister.Invalid", ex.Message));
        }

        dbContext.ControlledDrugRegisterEntries.Add(entry);

        // HIS-124: the physical write-off, which HIS-090 could not post because the gateway had no
        // disposal method. Until now the register entry was the ONLY record that the quantity was
        // gone -- Inventory still carried it as quarantined stock for ever, so the ledger and the
        // register disagreed permanently about a controlled drug. The stock leaves here.
        var product = await dbContext.MedicationProducts.AsNoTracking()
            .Where(p => p.Id == destruction.MedicationProductId)
            .Select(p => new { p.InventoryItemId })
            .FirstOrDefaultAsync(cancellationToken);

        var location = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.Id == destruction.PharmacyLocationId)
            .Select(l => new { l.WarehouseId, l.WarehouseLocationId })
            .FirstOrDefaultAsync(cancellationToken);

        if (product is null || location is null)
        {
            return Result.Failure<Guid>(Error.NotFound(
                "ControlledDestruction.StockUnresolvable",
                "The product or location behind this destruction no longer exists, so the write-off cannot be posted."));
        }

        var item = await dbContext.Items.AsNoTracking()
            .Where(i => i.Id == product.InventoryItemId)
            .Select(i => new { i.BaseUomId })
            .FirstOrDefaultAsync(cancellationToken);

        if (item is null)
        {
            return Result.Failure<Guid>(Error.NotFound(
                "ControlledDestruction.StockUnresolvable", "The inventory item behind this destruction no longer exists."));
        }

        // Out of Quarantine, which is where the collection step put it (HIS-090).
        var disposal = await stockGateway.DisposeAsync(
            new StockDisposalRequest(
                product.InventoryItemId,
                location.WarehouseId,
                destruction.Quantity,
                item.BaseUomId,
                DisposalReason.Other,
                DisposalMethod.Incineration,
                $"Controlled drug destruction {destruction.Id}",
                SourceKey: $"CONTROLLED-DESTRUCTION:{destruction.Id:N}",
                SourceStockStatus: StockStatus.Quarantine,
                StockLotId: destruction.StockLotId,
                LocationId: location.WarehouseLocationId,
                DisposedByUserId: userId,
                WitnessedByUserId: request.WitnessUserId,
                CertificateReference: destruction.CertificateReference),
            cancellationToken);

        if (disposal.IsFailure)
            return Result.Failure<Guid>(disposal.FirstError);

        destruction.AttachDestructionEntry(entry.Id, disposal.Value.TransactionId);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(destruction.Id);
    }
}
