using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Pharmacy;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.ControlledDrugs;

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
    Task<int> RecordDispenseAsync(
        Guid pharmacyLocationId,
        Guid? patientId,
        Guid pharmacyOrderId,
        IReadOnlyList<DispenseLine> lines,
        Guid performedByUserId,
        Guid? witnessUserId,
        DateTimeOffset occurredAt,
        CancellationToken cancellationToken);

    /// <summary>Posts return, waste and quarantine entries for whichever returned lines are controlled.</summary>
    Task<int> RecordReturnAsync(
        Guid pharmacyLocationId,
        IReadOnlyList<PharmacyReturnLine> lines,
        Guid performedByUserId,
        Guid? witnessUserId,
        DateTimeOffset occurredAt,
        CancellationToken cancellationToken);
}

public sealed class ControlledDrugRegistrar(IApplicationDbContext dbContext) : IControlledDrugRegistrar
{
    public async Task<int> RecordDispenseAsync(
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

        return posted;
    }

    public async Task<int> RecordReturnAsync(
        Guid pharmacyLocationId,
        IReadOnlyList<PharmacyReturnLine> lines,
        Guid performedByUserId,
        Guid? witnessUserId,
        DateTimeOffset occurredAt,
        CancellationToken cancellationToken)
    {
        var controlled = await ControlledConceptsAsync(lines.Select(l => l.MedicationConceptId), cancellationToken);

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
                reasonItemId: line.DispositionReasonItemId));

            posted++;
        }

        return posted;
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
