using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Pharmacy.Routing;
using GreenLand.Domain.Entities.Pharmacy;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.ControlledDrugs;

/// <summary>
/// Thrown when the custody matrix refuses a register write from inside a pipeline stage that has no
/// way to return a failure (HIS-090). Caught by the dispense handler and turned into a refusal --
/// the alternative, letting the stage report success, would move controlled stock with nothing in
/// the register to account for it.
/// </summary>
public sealed class ControlledCustodyRefusedException(string message) : Exception(message);

/// <summary>
/// Keeps the perpetual controlled-drug register in step with dispensing and returns (spec §22).
///
/// Called from inside the dispense and return commands, before their save, so the custody entry
/// commits in the same transaction as the movement it records -- a register that could lag behind the
/// shelf would be worse than no register. The caller hands over the lines it just built rather than
/// having them re-read, because at that point they exist only in the change tracker.
///
/// Nothing is posted for a medication that is not controlled: the register is a legal accountability
/// layer for a specific class of medication, not a second audit log for everything.
/// </summary>
public interface IControlledDrugRegistrar
{
    /// <summary>Posts issue entries for whichever dispensed lines are controlled. Returns how many were posted.</summary>
    Task<Result<int>> RecordDispenseAsync(
        Guid pharmacyLocationId,
        Guid? patientId,
        Guid pharmacyOrderId,
        IReadOnlyList<DispenseLine> lines,
        Guid performedByUserId,
        Guid? witnessUserId,
        DateTimeOffset occurredAt,
        CancellationToken cancellationToken);

    /// <summary>
    /// Posts an <see cref="ControlledRegisterEntryType.IssueToWard"/> entry for whichever floor-stock
    /// lines are controlled (HIS-078; spec §38, §22). The custody chain must not break at the ward
    /// door: stock that leaves the pharmacy for a trolley is still the pharmacy's to account for
    /// until the ward's signature is on it. Returns how many were posted.
    /// </summary>
    Task<Result<int>> RecordFloorStockIssueAsync(
        Guid pharmacyLocationId,
        Guid wardId,
        IReadOnlyList<FloorStockReplenishmentLine> lines,
        Guid performedByUserId,
        Guid? witnessUserId,
        DateTimeOffset occurredAt,
        CancellationToken cancellationToken);

    /// <summary>
    /// Posts the custody entries for what a kit actually gave a patient during a case (HIS-079;
    /// spec §14, §22). The stock left the shelf when the kit was assembled; this is the entry that
    /// says where it went, against the patient and the procedure. Returns how many were posted.
    /// </summary>
    Task<Result<int>> RecordKitConsumptionAsync(
        Guid pharmacyLocationId,
        Guid? patientId,
        string? procedureReference,
        IReadOnlyList<MedicationKitComponent> components,
        Guid performedByUserId,
        Guid? witnessUserId,
        DateTimeOffset occurredAt,
        CancellationToken cancellationToken);

    /// <summary>Posts return, waste and quarantine entries for whichever returned lines are controlled.</summary>
    Task<Result<int>> RecordReturnAsync(
        Guid pharmacyLocationId,
        IReadOnlyList<PharmacyReturnLine> lines,
        Guid performedByUserId,
        Guid? witnessUserId,
        DateTimeOffset occurredAt,
        CancellationToken cancellationToken,
        Guid? returnedByUserId = null);

    /// <summary>
    /// Posts the custody entries for a dispense reversed as a correction (HIS-056): quantity back
    /// into the pharmacy's holding, each entry linked to the issue it undoes. Controlled lines only;
    /// returns how many were posted.
    /// </summary>
    Task<Result<int>> RecordDispenseReversalAsync(
        Guid pharmacyLocationId,
        IReadOnlyList<DispenseLine> lines,
        IReadOnlyDictionary<Guid, Guid> reversalTransactionsByLine,
        Guid performedByUserId,
        Guid witnessUserId,
        DateTimeOffset occurredAt,
        CancellationToken cancellationToken);
}

public sealed class ControlledDrugRegistrar(IApplicationDbContext dbContext) : IControlledDrugRegistrar
{
    public async Task<Result<int>> RecordDispenseAsync(
        Guid pharmacyLocationId,
        Guid? patientId,
        Guid pharmacyOrderId,
        IReadOnlyList<DispenseLine> lines,
        Guid performedByUserId,
        Guid? witnessUserId,
        DateTimeOffset occurredAt,
        CancellationToken cancellationToken)
    {
        var controlled = await ControlledConceptsAsync(lines.Select(l => l.MedicationConceptId), cancellationToken);

        var authorized = await EnsureAuthorizedAsync(pharmacyLocationId, controlled, performedByUserId, occurredAt, cancellationToken);

        if (authorized.IsFailure)
            return Result.Failure<int>(authorized.FirstError);

        var posted = 0;

        foreach (var line in lines.Where(l => controlled.Contains(l.MedicationConceptId)))
        {
            dbContext.ControlledDrugRegisterEntries.Add(ControlledDrugRegisterEntry.Create(
                pharmacyLocationId,
                line.MedicationConceptId,
                line.MedicationProductId,
                ControlledRegisterEntryType.IssueToPatient,
                line.Quantity,
                occurredAt,
                performedByUserId,
                line.StockLotId,
                // An issue against a patient's order is witnessed by the dispense's independent
                // checker when there was one; the entry type itself does not require one.
                witnessUserId,
                patientId,
                pharmacyOrderId,
                line.Id,
                inventoryTransactionId: line.InventoryTransactionId));

            posted++;
        }

        return Result.Success(posted);
    }

    public async Task<Result<int>> RecordFloorStockIssueAsync(
        Guid pharmacyLocationId,
        Guid wardId,
        IReadOnlyList<FloorStockReplenishmentLine> lines,
        Guid performedByUserId,
        Guid? witnessUserId,
        DateTimeOffset occurredAt,
        CancellationToken cancellationToken)
    {
        if (lines.Count == 0)
            return Result.Success(0);

        var productIds = lines.Select(l => l.MedicationProductId).Distinct().ToList();

        var products = await dbContext.MedicationProducts.AsNoTracking()
            .Where(p => productIds.Contains(p.Id))
            .Select(p => new { p.Id, p.MedicationConceptId })
            .ToListAsync(cancellationToken);

        var conceptByProduct = products.ToDictionary(p => p.Id, p => p.MedicationConceptId);
        var controlled = await ControlledConceptsAsync(conceptByProduct.Values, cancellationToken);

        var authorized = await EnsureAuthorizedAsync(pharmacyLocationId, controlled, performedByUserId, occurredAt, cancellationToken);

        if (authorized.IsFailure)
            return Result.Failure<int>(authorized.FirstError);

        var posted = 0;

        foreach (var line in lines)
        {
            if (!conceptByProduct.TryGetValue(line.MedicationProductId, out var conceptId) || !controlled.Contains(conceptId))
                continue;

            dbContext.ControlledDrugRegisterEntries.Add(ControlledDrugRegisterEntry.Create(
                pharmacyLocationId,
                conceptId,
                line.MedicationProductId,
                ControlledRegisterEntryType.IssueToWard,
                line.RequestedQuantity,
                occurredAt,
                performedByUserId,
                line.StockLotId,
                // The ward's witness signs for the same movement the register records.
                witnessUserId,
                notes: $"Floor stock to ward {wardId:N}"));

            posted++;
        }

        return Result.Success(posted);
    }

    public async Task<Result<int>> RecordKitConsumptionAsync(
        Guid pharmacyLocationId,
        Guid? patientId,
        string? procedureReference,
        IReadOnlyList<MedicationKitComponent> components,
        Guid performedByUserId,
        Guid? witnessUserId,
        DateTimeOffset occurredAt,
        CancellationToken cancellationToken)
    {
        if (components.Count == 0)
            return Result.Success(0);

        var productIds = components.Select(c => c.MedicationProductId).Distinct().ToList();

        var products = await dbContext.MedicationProducts.AsNoTracking()
            .Where(p => productIds.Contains(p.Id))
            .Select(p => new { p.Id, p.MedicationConceptId })
            .ToListAsync(cancellationToken);

        var conceptByProduct = products.ToDictionary(p => p.Id, p => p.MedicationConceptId);
        var controlled = await ControlledConceptsAsync(conceptByProduct.Values, cancellationToken);

        var authorized = await EnsureAuthorizedAsync(pharmacyLocationId, controlled, performedByUserId, occurredAt, cancellationToken);

        if (authorized.IsFailure)
            return Result.Failure<int>(authorized.FirstError);

        var posted = 0;

        foreach (var component in components.Where(c => c.UsedQuantity > 0))
        {
            if (!conceptByProduct.TryGetValue(component.MedicationProductId, out var conceptId) || !controlled.Contains(conceptId))
                continue;

            dbContext.ControlledDrugRegisterEntries.Add(ControlledDrugRegisterEntry.Create(
                pharmacyLocationId,
                conceptId,
                component.MedicationProductId,
                ControlledRegisterEntryType.IssueToPatient,
                component.UsedQuantity,
                occurredAt,
                performedByUserId,
                component.StockLotId,
                witnessUserId,
                patientId,
                notes: string.IsNullOrWhiteSpace(procedureReference) ? "Used from a kit" : $"Used from a kit during {procedureReference}"));

            posted++;
        }

        return Result.Success(posted);
    }

    public async Task<Result<int>> RecordReturnAsync(
        Guid pharmacyLocationId,
        IReadOnlyList<PharmacyReturnLine> lines,
        Guid performedByUserId,
        Guid? witnessUserId,
        DateTimeOffset occurredAt,
        CancellationToken cancellationToken,
        Guid? returnedByUserId = null)
    {
        var controlled = await ControlledConceptsAsync(lines.Select(l => l.MedicationConceptId), cancellationToken);

        var authorized = await EnsureAuthorizedAsync(pharmacyLocationId, controlled, performedByUserId, occurredAt, cancellationToken);

        if (authorized.IsFailure)
            return Result.Failure<int>(authorized.FirstError);

        var posted = 0;

        foreach (var line in lines.Where(l => controlled.Contains(l.MedicationConceptId)))
        {
            // Restocked quantity comes back into dispensable custody. Wasted quantity is destroyed.
            // Quarantined quantity is neither -- it still exists but has left the dispensable holding,
            // so it posts as a transfer out rather than as a destruction that never happened.
            var entryType = line.Disposition switch
            {
                ReturnDisposition.Restock => ControlledRegisterEntryType.ReturnReceived,
                ReturnDisposition.Waste => ControlledRegisterEntryType.Waste,
                _ => ControlledRegisterEntryType.TransferOut,
            };

            dbContext.ControlledDrugRegisterEntries.Add(ControlledDrugRegisterEntry.Create(
                pharmacyLocationId,
                line.MedicationConceptId,
                line.MedicationProductId,
                entryType,
                line.Quantity,
                occurredAt,
                performedByUserId,
                line.StockLotId,
                witnessUserId,
                pharmacyReturnLineId: line.Id,
                inventoryTransactionId: line.InventoryTransactionId,
                reasonItemId: line.DispositionReasonItemId,
                counterpartyUserId: returnedByUserId));

            posted++;
        }

        return Result.Success(posted);
    }

    public async Task<Result<int>> RecordDispenseReversalAsync(
        Guid pharmacyLocationId,
        IReadOnlyList<DispenseLine> lines,
        IReadOnlyDictionary<Guid, Guid> reversalTransactionsByLine,
        Guid performedByUserId,
        Guid witnessUserId,
        DateTimeOffset occurredAt,
        CancellationToken cancellationToken)
    {
        var controlled = await ControlledConceptsAsync(lines.Select(l => l.MedicationConceptId), cancellationToken);
        var controlledLines = lines.Where(l => controlled.Contains(l.MedicationConceptId)).ToList();

        if (controlledLines.Count == 0)
            return Result.Success(0);

        var authorized = await EnsureAuthorizedAsync(
            pharmacyLocationId, controlledLines.Select(l => l.MedicationConceptId).Distinct().ToList(),
            performedByUserId, occurredAt, cancellationToken);

        if (authorized.IsFailure)
            return Result.Failure<int>(authorized.FirstError);

        var lineIds = controlledLines.Select(l => l.Id).ToList();
        var issueEntries = await dbContext.ControlledDrugRegisterEntries.AsNoTracking()
            .Where(e => e.DispenseLineId != null && lineIds.Contains(e.DispenseLineId.Value)
                        && e.EntryType == ControlledRegisterEntryType.IssueToPatient)
            .Select(e => new { e.DispenseLineId, e.Id, e.PatientId, e.PharmacyOrderId })
            .ToListAsync(cancellationToken);

        var posted = 0;

        foreach (var line in controlledLines)
        {
            var issue = issueEntries.FirstOrDefault(e => e.DispenseLineId == line.Id);

            // The quantity comes back into custody, so the balance moves as a return would; the link
            // to the issue entry is what says "correction" rather than "the patient handed it back".
            dbContext.ControlledDrugRegisterEntries.Add(ControlledDrugRegisterEntry.Create(
                pharmacyLocationId,
                line.MedicationConceptId,
                line.MedicationProductId,
                ControlledRegisterEntryType.ReturnReceived,
                line.Quantity,
                occurredAt,
                performedByUserId,
                line.StockLotId,
                witnessUserId,
                issue?.PatientId,
                issue?.PharmacyOrderId,
                line.Id,
                inventoryTransactionId: reversalTransactionsByLine.TryGetValue(line.Id, out var reversal) ? reversal : null,
                reversesEntryId: issue?.Id,
                notes: "Dispense reversed as a correction"));

            posted++;
        }

        return Result.Success(posted);
    }

    /// <summary>
    /// The custody gate (spec §22; HIS-090). Checked here because this is the one place every
    /// register write passes through: a gate on the screens is a gate with an endpoint around it.
    ///
    /// An empty matrix authorizes everybody — this ships into hospitals that are already running,
    /// and a feature that locks the controlled cupboard the moment it deploys is a feature that gets
    /// reverted at two in the morning. It binds from the moment somebody grants the first row.
    /// </summary>
    private async Task<Result> EnsureAuthorizedAsync(
        Guid pharmacyLocationId,
        IReadOnlyCollection<Guid> controlledConceptIds,
        Guid performedByUserId,
        DateTimeOffset occurredAt,
        CancellationToken cancellationToken)
    {
        if (controlledConceptIds.Count == 0)
            return Result.Success();

        // A register write while the cupboard's pharmacy is closed is exactly the event §14 wants on
        // the after-hours report, and it is recorded rather than refused.
        await AfterHoursStamp.RecordIfClosedAsync(
            dbContext, pharmacyLocationId, AfterHoursAction.ControlledRegisterWrite, performedByUserId, occurredAt,
            cancellationToken);

        if (!await ControlledAuthorizationGate.IsConfiguredAsync(dbContext, cancellationToken))
            return Result.Success();

        var onDate = DateOnly.FromDateTime(occurredAt.UtcDateTime);

        foreach (var conceptId in controlledConceptIds)
        {
            var schedule = await ControlledAuthorizationGate.ScheduleOfAsync(dbContext, conceptId, cancellationToken);

            if (!await ControlledAuthorizationGate.IsAuthorizedAsync(
                    dbContext, performedByUserId, pharmacyLocationId, schedule, onDate, cancellationToken))
            {
                return Result.Failure(Error.Forbidden(
                    "ControlledAuthorization.NotAuthorized",
                    "You are not authorized for controlled drugs of this schedule at this location."));
            }
        }

        return Result.Success();
    }

    private async Task<HashSet<Guid>> ControlledConceptsAsync(
        IEnumerable<Guid> conceptIds, CancellationToken cancellationToken)
    {
        var ids = conceptIds.Distinct().ToList();

        if (ids.Count == 0)
            return [];

        var controlled = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => ids.Contains(c.Id) && c.IsControlled)
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);

        return [.. controlled];
    }
}
