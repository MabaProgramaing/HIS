using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// Where one physical cart or kit is in its cycle (spec §38).
///
/// There is no separate "Resealed": a unit that has been resealed is sealed, and a board asking
/// "which carts are ready?" must not have to know both words. The reseal is recorded as an event —
/// a new seal number, a new sealed-at, the cycle count — on a unit that is <see cref="Sealed"/>
/// again.
/// </summary>
public enum MedicationKitStatus
{
    /// <summary>Contents issued into it, seal intact, ready to be used.</summary>
    Sealed = 1,

    /// <summary>The seal is broken. Who broke it and for whom is on the record.</summary>
    InUse = 2,

    /// <summary>Counted back in: what was used and what came back, per component. Awaiting reassembly.</summary>
    Reconciled = 3,

    /// <summary>Taken out of service.</summary>
    Retired = 4,
}

/// <summary>
/// One physical cart or kit (spec §38, §14): the real lots inside it, the seal that says nobody has,
/// and the record of each time somebody did.
///
/// The stock in a sealed unit has left the pharmacy's available shelf — it was issued when the unit
/// was assembled — so this is the only record of where those lots are. That is why every component
/// carries its lot and expiry: a recall has to be able to reach a trolley on a ward at three in the
/// morning, and "somewhere in a cart" is not an answer.
/// </summary>
public sealed class MedicationKit : AuditableEntity
{
    public Guid KitTemplateId { get; private set; }

    public string Code { get; private set; } = null!;

    /// <summary>The pharmacy that assembles and reseals it.</summary>
    public Guid PharmacyLocationId { get; private set; }

    /// <summary>Where the unit physically stands — a ward, a theatre. Null while it is in the pharmacy.</summary>
    public Guid? WardId { get; private set; }

    public string? LocationNote { get; private set; }

    public MedicationKitStatus Status { get; private set; } = MedicationKitStatus.Sealed;

    /// <summary>The seal on it now. A different number from last cycle is how a ward knows it was opened.</summary>
    public string? SealNumber { get; private set; }

    public DateTimeOffset? SealedAt { get; private set; }

    public Guid? SealedByUserId { get; private set; }

    /// <summary>How many times this unit has been assembled and sealed; the cycle a reconciliation belongs to.</summary>
    public int CycleCount { get; private set; }

    /// <summary>The soonest expiry among its components — what an expiry sweep reads.</summary>
    public DateOnly? EarliestComponentExpiry { get; private set; }

    // ---- The current opening -----------------------------------------------------------------------

    public DateTimeOffset? SealBrokenAt { get; private set; }

    public Guid? SealBrokenByUserId { get; private set; }

    /// <summary>Who it was opened for, when that is known (spec §14: link OR consumption to patient/procedure).</summary>
    public Guid? PatientId { get; private set; }

    public Guid? EncounterId { get; private set; }

    /// <summary>An opaque reference to the procedure or case; pharmacy does not own the surgical record.</summary>
    public string? ProcedureReference { get; private set; }

    public string? UseReason { get; private set; }

    public DateTimeOffset? ReconciledAt { get; private set; }

    public Guid? ReconciledByUserId { get; private set; }

    public Guid? ReconciliationWitnessUserId { get; private set; }

    public bool IsActive { get; private set; }

    private readonly List<MedicationKitComponent> _components = [];

    public IReadOnlyCollection<MedicationKitComponent> Components => _components.AsReadOnly();

    /// <summary>True when any component in it is controlled or high-alert.</summary>
    public bool RequiresWitness => _components.Any(c => c.RequiresWitness);

    public bool IsSealed => Status is MedicationKitStatus.Sealed;

    private MedicationKit()
    {
    }

    public static MedicationKit Create(Guid kitTemplateId, string code, Guid pharmacyLocationId, Guid? wardId = null, string? locationNote = null)
    {
        if (kitTemplateId == Guid.Empty)
            throw new ArgumentException("A template is required.", nameof(kitTemplateId));

        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("A code is required.", nameof(code));

        if (pharmacyLocationId == Guid.Empty)
            throw new ArgumentException("An owning pharmacy is required.", nameof(pharmacyLocationId));

        return new MedicationKit
        {
            KitTemplateId = kitTemplateId,
            Code = code.Trim().ToUpperInvariant(),
            PharmacyLocationId = pharmacyLocationId,
            WardId = wardId,
            LocationNote = string.IsNullOrWhiteSpace(locationNote) ? null : locationNote.Trim(),
            Status = MedicationKitStatus.Reconciled,
            IsActive = true,
        };
    }

    /// <summary>
    /// Records a component the pharmacy has physically put in and issued out of stock. Allowed only
    /// while the unit is open: a sealed cart whose contents can still be edited is not sealed.
    /// </summary>
    public MedicationKitComponent AddComponent(
        Guid medicationProductId,
        Guid inventoryItemId,
        decimal quantity,
        Guid? stockLotId,
        string? lotNumber,
        DateOnly? expiryDate,
        Guid? inventoryTransactionId,
        bool requiresWitness)
    {
        if (Status is MedicationKitStatus.Sealed)
            throw new InvalidOperationException("Break the seal before changing what is in the kit.");

        if (Status is MedicationKitStatus.Retired)
            throw new InvalidOperationException("A retired kit cannot be filled.");

        var component = MedicationKitComponent.Create(
            medicationProductId, inventoryItemId, quantity, stockLotId, lotNumber, expiryDate,
            inventoryTransactionId, requiresWitness);

        _components.Add(component);
        RecalculateEarliestExpiry();

        return component;
    }

    /// <summary>Seals the unit and starts a new cycle. Refuses an empty kit: a seal over nothing is a lie.</summary>
    public void Seal(string sealNumber, Guid sealedByUserId, DateTimeOffset sealedAt)
    {
        if (Status is MedicationKitStatus.Sealed)
            throw new InvalidOperationException("This kit is already sealed.");

        if (Status is MedicationKitStatus.Retired)
            throw new InvalidOperationException("A retired kit cannot be sealed.");

        if (string.IsNullOrWhiteSpace(sealNumber))
            throw new ArgumentException("A seal number is required.", nameof(sealNumber));

        if (_components.Count == 0)
            throw new InvalidOperationException("A kit with no contents cannot be sealed.");

        SealNumber = sealNumber.Trim();
        SealedAt = sealedAt;
        SealedByUserId = sealedByUserId;
        Status = MedicationKitStatus.Sealed;
        CycleCount++;

        // The opening this seal closes is finished; the next one starts clean.
        SealBrokenAt = null;
        SealBrokenByUserId = null;
        PatientId = null;
        EncounterId = null;
        ProcedureReference = null;
        UseReason = null;
        ReconciledAt = null;
        ReconciledByUserId = null;
        ReconciliationWitnessUserId = null;

        RecalculateEarliestExpiry();
    }

    /// <summary>
    /// The seal is broken: in an arrest, for a case, or because the pharmacy is replacing something
    /// that is about to expire. Who and why is the point — an emergency cart opened without a record
    /// is how controlled stock goes missing.
    /// </summary>
    public void BreakSeal(
        Guid brokenByUserId,
        DateTimeOffset brokenAt,
        Guid? patientId = null,
        Guid? encounterId = null,
        string? procedureReference = null,
        string? reason = null)
    {
        if (Status is not MedicationKitStatus.Sealed)
            throw new InvalidOperationException($"A kit in {Status} status has no seal to break.");

        if (brokenByUserId == Guid.Empty)
            throw new ArgumentException("The person breaking the seal is required.", nameof(brokenByUserId));

        Status = MedicationKitStatus.InUse;
        SealBrokenAt = brokenAt;
        SealBrokenByUserId = brokenByUserId;
        PatientId = patientId;
        EncounterId = encounterId;
        ProcedureReference = string.IsNullOrWhiteSpace(procedureReference) ? null : procedureReference.Trim();
        UseReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        SealNumber = null;
    }

    /// <summary>
    /// Counts the opened kit back in. Every component must be accounted for — used plus returned
    /// cannot exceed what was in it — and a kit holding controlled or high-alert stock needs a
    /// witness who is not the person counting.
    /// </summary>
    public void Reconcile(Guid reconciledByUserId, Guid? witnessUserId, DateTimeOffset reconciledAt)
    {
        if (Status is not MedicationKitStatus.InUse)
            throw new InvalidOperationException($"A kit in {Status} status is not open to be reconciled.");

        if (reconciledByUserId == Guid.Empty)
            throw new ArgumentException("The person reconciling is required.", nameof(reconciledByUserId));

        if (RequiresWitness && witnessUserId is null)
            throw new InvalidOperationException("This kit holds controlled or high-alert stock and needs a witness.");

        if (witnessUserId == reconciledByUserId)
            throw new InvalidOperationException("The witness cannot be the person reconciling.");

        var unaccounted = _components.FirstOrDefault(c => !c.IsAccountedFor);

        if (unaccounted is not null)
        {
            throw new InvalidOperationException(
                $"Component {unaccounted.LotNumber ?? unaccounted.MedicationProductId.ToString()} is not accounted for: "
                + $"{unaccounted.Quantity} went in, {unaccounted.UsedQuantity} used and {unaccounted.ReturnedQuantity} returned.");
        }

        Status = MedicationKitStatus.Reconciled;
        ReconciledAt = reconciledAt;
        ReconciledByUserId = reconciledByUserId;
        ReconciliationWitnessUserId = witnessUserId;
    }

    /// <summary>Drops the components that have been used or returned, leaving what stayed in the kit.</summary>
    public void ClearConsumedComponents()
    {
        if (Status is not MedicationKitStatus.Reconciled)
            throw new InvalidOperationException("Only a reconciled kit can be emptied of what left it.");

        _components.RemoveAll(c => c.RemainingQuantity <= 0);

        foreach (var component in _components)
            component.CarryForward();

        RecalculateEarliestExpiry();
    }

    public void MoveTo(Guid? wardId, string? locationNote)
    {
        WardId = wardId;
        LocationNote = string.IsNullOrWhiteSpace(locationNote) ? null : locationNote.Trim();
    }

    public void Retire()
    {
        Status = MedicationKitStatus.Retired;
        IsActive = false;
        SealNumber = null;
    }

    /// <summary>True when the soonest component expiry falls inside the template's warning window.</summary>
    public bool IsExpiringWithin(int days, DateOnly asOf) =>
        EarliestComponentExpiry is { } expiry && expiry.DayNumber - asOf.DayNumber <= days;

    private void RecalculateEarliestExpiry() =>
        EarliestComponentExpiry = _components
            .Where(c => c.ExpiryDate is not null && c.RemainingQuantity > 0)
            .Select(c => c.ExpiryDate!.Value)
            .DefaultIfEmpty()
            .Min() is var min && min == default ? null : min;
}

/// <summary>One lot physically inside a kit, and what became of it when the kit was opened.</summary>
public sealed class MedicationKitComponent : AuditableEntity
{
    public Guid KitInstanceId { get; private set; }

    public Guid MedicationProductId { get; private set; }

    public Guid InventoryItemId { get; private set; }

    /// <summary>How much of this lot went into the kit.</summary>
    public decimal Quantity { get; private set; }

    public Guid? StockLotId { get; private set; }

    public string? LotNumber { get; private set; }

    public DateOnly? ExpiryDate { get; private set; }

    /// <summary>The Inventory issue that took this quantity off the pharmacy's shelf and into the kit.</summary>
    public Guid? InventoryTransactionId { get; private set; }

    /// <summary>Given to the patient during the case; charged and never returned to stock.</summary>
    public decimal UsedQuantity { get; private set; }

    /// <summary>Came back unused and went back on the shelf.</summary>
    public decimal ReturnedQuantity { get; private set; }

    public bool RequiresWitness { get; private set; }

    public decimal RemainingQuantity => Quantity - UsedQuantity - ReturnedQuantity;

    /// <summary>Nothing has gone missing: what went in is used, returned, or still in the kit.</summary>
    public bool IsAccountedFor => RemainingQuantity >= 0;

    private MedicationKitComponent()
    {
    }

    internal static MedicationKitComponent Create(
        Guid medicationProductId,
        Guid inventoryItemId,
        decimal quantity,
        Guid? stockLotId,
        string? lotNumber,
        DateOnly? expiryDate,
        Guid? inventoryTransactionId,
        bool requiresWitness)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "A component must have a quantity.");

        return new MedicationKitComponent
        {
            MedicationProductId = medicationProductId,
            InventoryItemId = inventoryItemId,
            Quantity = quantity,
            StockLotId = stockLotId,
            LotNumber = string.IsNullOrWhiteSpace(lotNumber) ? null : lotNumber.Trim(),
            ExpiryDate = expiryDate,
            InventoryTransactionId = inventoryTransactionId,
            RequiresWitness = requiresWitness,
        };
    }

    /// <summary>Records the post-case count for this lot. Refuses to account for more than went in.</summary>
    public void RecordOutcome(decimal usedQuantity, decimal returnedQuantity)
    {
        if (usedQuantity < 0 || returnedQuantity < 0)
            throw new ArgumentOutOfRangeException(nameof(usedQuantity), "Quantities cannot be negative.");

        if (usedQuantity + returnedQuantity > Quantity)
        {
            throw new InvalidOperationException(
                $"{usedQuantity + returnedQuantity} accounted for, but only {Quantity} of this lot went into the kit.");
        }

        UsedQuantity = usedQuantity;
        ReturnedQuantity = returnedQuantity;
    }

    /// <summary>What stayed in the kit becomes the new starting quantity for the next cycle.</summary>
    internal void CarryForward()
    {
        Quantity = RemainingQuantity;
        UsedQuantity = 0m;
        ReturnedQuantity = 0m;
    }
}
