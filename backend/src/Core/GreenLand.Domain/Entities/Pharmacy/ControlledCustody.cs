using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// Who may touch controlled drugs, where, and of which schedule (spec §22; HIS-090).
///
/// One row authorizes a role at a location for a class of controlled medicine between two dates.
/// The model is a matrix rather than a permission because the question is not "may this person use
/// the controlled-drug screens" — that is what <c>pharmacy:controlled:*</c> answers — but "is this
/// person authorized for schedule II at the theatre satellite this month". A pharmacist who moved
/// wards, a locum whose authorization ran out, a technician authorized for one store and not
/// another: none of those are permission questions, and answering them with permissions would mean
/// a permission per location per schedule.
///
/// A null <see cref="PharmacyLocationId"/> authorizes the role everywhere; a null
/// <see cref="ControlledCategoryItemId"/> authorizes it for every schedule. Both null is the
/// enterprise-wide grant a small hospital will use, and is still a row somebody had to create and
/// can date-limit.
/// </summary>
public sealed class ControlledAuthorization : AuditableEntity
{
    /// <summary>Null = every pharmacy location.</summary>
    public Guid? PharmacyLocationId { get; private set; }

    public Guid RoleId { get; private set; }

    /// <summary>The "controlled-category" catalogue item (the schedule). Null = every schedule.</summary>
    public Guid? ControlledCategoryItemId { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    /// <summary>Null = open-ended. A locum's authorization should not be.</summary>
    public DateOnly? EffectiveTo { get; private set; }

    public bool IsActive { get; private set; }

    public string? Notes { get; private set; }

    private ControlledAuthorization()
    {
    }

    public static ControlledAuthorization Create(
        Guid roleId,
        DateOnly effectiveFrom,
        Guid? pharmacyLocationId = null,
        Guid? controlledCategoryItemId = null,
        DateOnly? effectiveTo = null,
        string? notes = null)
    {
        if (roleId == Guid.Empty)
            throw new ArgumentException("A role is required.", nameof(roleId));

        if (effectiveTo is { } end && end < effectiveFrom)
            throw new ArgumentException("An authorization cannot end before it starts.", nameof(effectiveTo));

        return new ControlledAuthorization
        {
            RoleId = roleId,
            PharmacyLocationId = pharmacyLocationId,
            ControlledCategoryItemId = controlledCategoryItemId,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo,
            IsActive = true,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
    }

    /// <summary>Whether this row covers a location, a schedule and a date.</summary>
    public bool Covers(Guid pharmacyLocationId, Guid? controlledCategoryItemId, DateOnly onDate) =>
        IsActive
        && EffectiveFrom <= onDate
        && (EffectiveTo is null || EffectiveTo >= onDate)
        && (PharmacyLocationId is null || PharmacyLocationId == pharmacyLocationId)
        && (ControlledCategoryItemId is null || ControlledCategoryItemId == controlledCategoryItemId);

    public void Revise(DateOnly effectiveFrom, DateOnly? effectiveTo, string? notes)
    {
        if (effectiveTo is { } end && end < effectiveFrom)
            throw new ArgumentException("An authorization cannot end before it starts.", nameof(effectiveTo));

        EffectiveFrom = effectiveFrom;
        EffectiveTo = effectiveTo;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public void Withdraw() => IsActive = false;
}

/// <summary>
/// Where a quantity is in the destruction chain (spec §22; HIS-090). Three states because the
/// custody gap they close is real: stock collected for destruction has left the working shelf and
/// has not yet been destroyed, and if nothing names that state it is either still counted where it
/// no longer is, or already written off while it is still in the building.
/// </summary>
public enum ControlledDestructionStatus
{
    /// <summary>Taken from the shelf and signed for, awaiting transfer to the destruction store.</summary>
    Collected = 1,

    /// <summary>In the destruction store, under its own custody, awaiting the destruction event.</summary>
    HeldInDestructionStore = 2,

    Destroyed = 3,

    /// <summary>Abandoned before destruction; the quantity goes back to the shelf with a reversal.</summary>
    Cancelled = 4,
}

/// <summary>
/// One controlled quantity's chain of custody from shelf to destruction (spec §22; HIS-090).
///
/// Two witnesses, not one. The collection is witnessed by whoever was there when it left the shelf;
/// the destruction is witnessed by a second person who watched it actually happen. One signature
/// covering both is a signature that somebody collected a drug and, some days later, said it was
/// destroyed — which is precisely the gap the chain exists to close.
/// </summary>
public sealed class ControlledDestruction : AuditableEntity
{
    public Guid PharmacyLocationId { get; private set; }

    public Guid MedicationConceptId { get; private set; }

    public Guid MedicationProductId { get; private set; }

    public Guid? StockLotId { get; private set; }

    public decimal Quantity { get; private set; }

    public ControlledDestructionStatus Status { get; private set; }

    public Guid? ReasonItemId { get; private set; }

    // ---- Collection -----------------------------------------------------------------------------

    public DateTimeOffset CollectedAt { get; private set; }

    public Guid CollectedByUserId { get; private set; }

    /// <summary>The person who watched it leave the shelf.</summary>
    public Guid CollectionWitnessUserId { get; private set; }

    /// <summary>The register entry that took it out of the working balance.</summary>
    public Guid? CollectionRegisterEntryId { get; private set; }

    // ---- Holding --------------------------------------------------------------------------------

    public DateTimeOffset? HeldAt { get; private set; }

    public Guid? HeldByUserId { get; private set; }

    /// <summary>Free-text location of the destruction store, e.g. a safe reference.</summary>
    public string? DestructionStoreReference { get; private set; }

    // ---- Destruction ----------------------------------------------------------------------------

    public DateTimeOffset? DestroyedAt { get; private set; }

    public Guid? DestroyedByUserId { get; private set; }

    /// <summary>The person who watched the destruction itself — never the same as the collection witness's
    /// signature, nor the collector's, nor the destroyer's. Enforced by
    /// <see cref="IsIndependentDestructionWitness"/> when <see cref="Destroy"/> records it; until HIS-151
    /// this sentence was the only place any of that was stated.</summary>
    public Guid? DestructionWitnessUserId { get; private set; }

    /// <summary>The method, from the "controlled-destruction-method" catalogue. Coded: a regulator counts methods.</summary>
    public Guid? MethodItemId { get; private set; }

    /// <summary>
    /// The certificate as an HIS-092 attachment (spec §44; HIS-124). A document with a hash, a scan
    /// and a classification, which is what a certificate has to be if a regulator is ever shown it.
    /// </summary>
    public Guid? CertificateAttachmentId { get; private set; }

    /// <summary>
    /// The certificate reference as it was recorded before attachments existed (HIS-090), <b>kept
    /// readable beside the new field rather than migrated away</b>. For a destruction recorded then,
    /// this string is the only evidence that destruction has, and a regulator asking about a
    /// two-year-old incineration is entitled to whatever was written down at the time.
    /// </summary>
    public string? CertificateReference { get; private set; }

    /// <summary>The Inventory disposal movement, so the ledger and the register agree.</summary>
    public Guid? InventoryTransactionId { get; private set; }

    public Guid? DestructionRegisterEntryId { get; private set; }

    public string? Notes { get; private set; }

    private ControlledDestruction()
    {
    }

    public static ControlledDestruction Collect(
        Guid pharmacyLocationId,
        Guid medicationConceptId,
        Guid medicationProductId,
        decimal quantity,
        DateTimeOffset collectedAt,
        Guid collectedByUserId,
        Guid collectionWitnessUserId,
        Guid? stockLotId = null,
        Guid? reasonItemId = null,
        string? notes = null)
    {
        if (pharmacyLocationId == Guid.Empty)
            throw new ArgumentException("A pharmacy location is required.", nameof(pharmacyLocationId));

        if (quantity <= 0)
            throw new ArgumentException("A destruction records a positive quantity.", nameof(quantity));

        if (collectedByUserId == Guid.Empty)
            throw new ArgumentException("A collecting user is required.", nameof(collectedByUserId));

        if (collectionWitnessUserId == Guid.Empty)
            throw new ArgumentException("A collection witness is required.", nameof(collectionWitnessUserId));

        if (collectionWitnessUserId == collectedByUserId)
            throw new ArgumentException("A witness must be someone other than the person collecting.", nameof(collectionWitnessUserId));

        return new ControlledDestruction
        {
            PharmacyLocationId = pharmacyLocationId,
            MedicationConceptId = medicationConceptId,
            MedicationProductId = medicationProductId,
            StockLotId = stockLotId,
            Quantity = quantity,
            Status = ControlledDestructionStatus.Collected,
            CollectedAt = collectedAt,
            CollectedByUserId = collectedByUserId,
            CollectionWitnessUserId = collectionWitnessUserId,
            ReasonItemId = reasonItemId,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
    }

    public void AttachCollectionEntry(Guid registerEntryId) => CollectionRegisterEntryId = registerEntryId;

    public void MoveToStore(DateTimeOffset at, Guid heldByUserId, string? storeReference)
    {
        if (Status is not ControlledDestructionStatus.Collected)
            throw new InvalidOperationException($"Only a collected quantity moves to the destruction store; this one is {Status}.");

        Status = ControlledDestructionStatus.HeldInDestructionStore;
        HeldAt = at;
        HeldByUserId = heldByUserId;
        DestructionStoreReference = string.IsNullOrWhiteSpace(storeReference) ? null : storeReference.Trim();
    }

    public void Destroy(
        DateTimeOffset at,
        Guid destroyedByUserId,
        Guid destructionWitnessUserId,
        Guid? methodItemId,
        string? certificateReference)
    {
        if (Status is not (ControlledDestructionStatus.Collected or ControlledDestructionStatus.HeldInDestructionStore))
            throw new InvalidOperationException($"A quantity in status '{Status}' cannot be destroyed.");

        if (destroyedByUserId == Guid.Empty)
            throw new ArgumentException("A destroying user is required.", nameof(destroyedByUserId));

        if (destructionWitnessUserId == Guid.Empty)
            throw new ArgumentException("A destruction witness is required.", nameof(destructionWitnessUserId));

        // The two-person rule, enforced here rather than described somewhere else (HIS-151). Before this
        // there was ONE comparison -- against the person destroying -- while the class comment promised a
        // destruction witness is "never the same as the collection witness", and nothing compared those
        // two ids anywhere. So one person could witness the collection AND the destruction and the chain
        // still reported itself complete. Shape copied from PharmacyBreakGlassAccess.Review, which
        // refuses self-review the same way.
        if (!IsIndependentDestructionWitness(
                destructionWitnessUserId, destroyedByUserId, CollectedByUserId, CollectionWitnessUserId))
        {
            throw new ArgumentException(
                destructionWitnessUserId == destroyedByUserId
                    ? "A witness must be someone other than the person destroying."
                    : destructionWitnessUserId == CollectedByUserId
                        ? "A destruction witness must be someone other than the person who collected the quantity."
                        : "A destruction witness must be someone other than the person who witnessed the collection.",
                nameof(destructionWitnessUserId));
        }

        Status = ControlledDestructionStatus.Destroyed;
        DestroyedAt = at;
        DestroyedByUserId = destroyedByUserId;
        DestructionWitnessUserId = destructionWitnessUserId;
        MethodItemId = methodItemId;
        CertificateReference = string.IsNullOrWhiteSpace(certificateReference) ? null : certificateReference.Trim();
    }

    public void AttachDestructionEntry(Guid registerEntryId, Guid? inventoryTransactionId)
    {
        DestructionRegisterEntryId = registerEntryId;
        InventoryTransactionId = inventoryTransactionId;
    }

    /// <summary>
    /// Attaches the certificate document (HIS-124). Allowed after destruction, because a certificate
    /// is signed and scanned afterwards — refusing it then would mean no destruction ever gets one.
    /// </summary>
    public void AttachCertificate(Guid attachmentId)
    {
        if (attachmentId == Guid.Empty)
            throw new ArgumentException("A certificate document is required.", nameof(attachmentId));

        if (Status is ControlledDestructionStatus.Cancelled)
            throw new InvalidOperationException("A cancelled destruction has no certificate.");

        CertificateAttachmentId = attachmentId;
    }

    public void Cancel()
    {
        if (Status is ControlledDestructionStatus.Destroyed)
            throw new InvalidOperationException("A destroyed quantity cannot be cancelled.");

        Status = ControlledDestructionStatus.Cancelled;
    }

    /// <summary>
    /// Whether the chain is complete: a destruction event, and a destruction witness independent of
    /// everyone already in the chain.
    ///
    /// <para>
    /// <b>This now derives from the enforced rule instead of stating its own version of it (HIS-151),</b>
    /// which is how the two drifted apart in the first place. The old expression compared the destruction
    /// witness to <see cref="CollectedByUserId"/> while the comment above
    /// <see cref="DestructionWitnessUserId"/> promised independence from
    /// <see cref="CollectionWitnessUserId"/> — a field twenty lines away that the expression never
    /// mentioned. A property is the wrong place for an invariant regardless: it reports on records that
    /// are already saved, so at best it describes a breach that has already happened.
    /// </para>
    /// </summary>
    public bool IsWitnessedEndToEnd =>
        Status is ControlledDestructionStatus.Destroyed
        && DestructionWitnessUserId is { } witnessUserId
        && DestroyedByUserId is { } destroyedByUserId
        && IsIndependentDestructionWitness(
            witnessUserId, destroyedByUserId, CollectedByUserId, CollectionWitnessUserId);

    /// <summary>
    /// The whole of the two-person rule, in one place: a destruction witness is nobody who is already in
    /// the chain (HIS-151).
    ///
    /// <para>
    /// <b>Three comparisons, and all three are wanted.</b> Against the person <b>destroying</b>, which was
    /// the only one enforced before. Against the person who <b>collected</b> the quantity, which the old
    /// display property made and the domain did not. And against the person who <b>witnessed the
    /// collection</b>, which the class comment promised and <em>nothing in the file made at all</em> —
    /// so one signature could cover both ends of a controlled-drug destruction chain.
    /// </para>
    ///
    /// <para>
    /// Kept private and static so <see cref="Destroy"/> and <see cref="IsWitnessedEndToEnd"/> cannot
    /// answer this question differently again.
    /// </para>
    /// </summary>
    private static bool IsIndependentDestructionWitness(
        Guid witnessUserId, Guid destroyedByUserId, Guid collectedByUserId, Guid collectionWitnessUserId) =>
        witnessUserId != destroyedByUserId
        && witnessUserId != collectedByUserId
        && witnessUserId != collectionWitnessUserId;
}

/// <summary>What somebody did with controlled-drug records (spec §22, §47; HIS-090).</summary>
public enum ControlledAccessKind
{
    /// <summary>A register report was exported to a file.</summary>
    RegisterExport = 1,

    /// <summary>A patient's controlled-drug history was opened.</summary>
    PatientHistoryView = 2,
}

/// <summary>
/// The enhanced audit §22 and §47 ask for: not only who changed a controlled record, but who
/// <em>read</em> one and what they took away.
///
/// This is separate from the ordinary action audit on purpose. An export is not a mutation, so the
/// mutation audit would never see it — and an export is exactly the event a diversion investigation
/// wants: who pulled the whole register for last March, and when. Reads of a patient's controlled
/// history are recorded for the same reason.
/// </summary>
public sealed class ControlledAccessRecord : AuditableEntity
{
    public ControlledAccessKind Kind { get; private set; }

    public Guid UserId { get; private set; }

    public DateTimeOffset AccessedAt { get; private set; }

    public Guid? PharmacyLocationId { get; private set; }

    public Guid? PatientId { get; private set; }

    /// <summary>The window the export or the view covered.</summary>
    public DateTimeOffset? FromDate { get; private set; }

    public DateTimeOffset? ToDate { get; private set; }

    /// <summary>How many rows left the building. A count is what makes an export comparable to the next one.</summary>
    public int RowCount { get; private set; }

    public string? Format { get; private set; }

    /// <summary>
    /// A SHA-256 over the exported content (spec §22; HIS-116). A row count says two exports were the
    /// same size; a hash says they were the same export. When a regulator produces a file and asks
    /// whether it is the one this system issued, this is the only field that can answer — and
    /// re-running the same period reproduces it, because the digest is taken over the canonical rows
    /// rather than over a rendering.
    /// </summary>
    public string? ContentHash { get; private set; }

    /// <summary>
    /// Which schedule the export covered, when it was narrowed to one ("controlled-category"
    /// catalog). A regulator asks for Schedule II, not for "everything at this location".
    /// </summary>
    public Guid? ControlledCategoryItemId { get; private set; }

    private ControlledAccessRecord()
    {
    }

    public static ControlledAccessRecord Record(
        ControlledAccessKind kind,
        Guid userId,
        DateTimeOffset accessedAt,
        Guid? pharmacyLocationId = null,
        Guid? patientId = null,
        DateTimeOffset? fromDate = null,
        DateTimeOffset? toDate = null,
        int rowCount = 0,
        string? format = null,
        string? contentHash = null,
        Guid? controlledCategoryItemId = null)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("An accessing user is required.", nameof(userId));

        return new ControlledAccessRecord
        {
            Kind = kind,
            UserId = userId,
            AccessedAt = accessedAt,
            PharmacyLocationId = pharmacyLocationId,
            PatientId = patientId,
            FromDate = fromDate,
            ToDate = toDate,
            RowCount = rowCount < 0 ? 0 : rowCount,
            Format = string.IsNullOrWhiteSpace(format) ? null : format.Trim(),
            ContentHash = string.IsNullOrWhiteSpace(contentHash) ? null : contentHash.Trim(),
            ControlledCategoryItemId = controlledCategoryItemId,
        };
    }
}
