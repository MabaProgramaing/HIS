using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// One physical, non-consumable device the hospital looks after: a NuStep machine, a wheelchair, a
/// centrifuge, a dumbbell.
///
/// <para><b>Why this is not a stock balance.</b> Consumables are counted — forty boxes of gloves is
/// one fact about a quantity. Equipment is identified: six NuStep machines are six things, each with
/// its own serial, its own room, its own custodian and its own service history, and "six" is almost
/// never the question anyone asks about them. So the catalogue entry stays in <see cref="Item"/>
/// (where <see cref="ItemType.DeviceAsset"/> already exists, already requiring a UDI) and each
/// physical unit gets a row here.</para>
///
/// <para><b>Why this is not Billing's FixedAsset.</b> <see cref="FixedAssetId"/> is optional on
/// purpose. Not everything worth tracking is worth capitalising: a dumbbell is below any sane
/// capitalisation threshold, donated kit has no acquisition cost to depreciate, and a loaned
/// demonstrator belongs to someone else entirely. Each of those still needs a tag, a room and a
/// maintenance schedule. Forcing a register row on them would mean inventing a GL account trio and a
/// useful life for a dumbbell, so the financial link is a nullable id and the two questions — what
/// do we look after, what do we depreciate — are answered separately and truthfully.</para>
///
/// <para><b>Why the cross-module ids are plain Guids.</b> <see cref="FixedAssetId"/>,
/// <see cref="OrgUnitId"/>, <see cref="RoomId"/>, <see cref="CustodianUserId"/> and
/// <see cref="FacilityId"/> all point at records owned by Billing, HR and EMR. This codebase keeps
/// each module's domain entities independent of one another, which is why Billing carries its own
/// shadow Department and CostCenter rather than referencing HR's; the same rule applies in this
/// direction, so these are ids validated by the handler rather than navigation properties. The
/// precedent is <c>Item.ProcedureCode</c>, a plain string into the EMR catalogue so that Inventory
/// never depends on that schema.</para>
/// </summary>
public sealed class EquipmentUnit : AuditableEntity
{
    /// <summary>The catalogue entry this is one of — the model, not the machine.</summary>
    public Guid ItemId { get; private set; }

    /// <summary>
    /// What is printed on the sticker, and what a scanner reads. Globally unique: a tag is useless
    /// if two devices answer to it, and unlike a warehouse location code there is no enclosing
    /// scope to make it unique within.
    /// </summary>
    public string AssetTag { get; private set; } = null!;

    /// <summary>
    /// The manufacturer's serial. Null is a real state, not missing data: low-value kit genuinely
    /// has none, which is why six identical dumbbells get six asset tags and no serials.
    /// </summary>
    public string? SerialNumber { get; private set; }

    public EquipmentStatus Status { get; private set; }

    public Guid? FacilityId { get; private set; }

    /// <summary>
    /// The department or ward holding it, as an HR <c>OrgUnit</c> id — the only real org tree in the
    /// system, and the one whose node types already include both department and ward.
    /// </summary>
    public Guid? OrgUnitId { get; private set; }

    /// <summary>
    /// The EMR <c>Room</c> id, independent of <see cref="OrgUnitId"/> rather than beneath it. The
    /// two trees do not meet: an EMR Ward has no facility and no parent, and a physiotherapy gym has
    /// an org unit and no room at all.
    /// </summary>
    public Guid? RoomId { get; private set; }

    /// <summary>
    /// Who is answerable for it, as an <c>AppUser</c> id rather than an HR employee id. Inventory
    /// and Pharmacy identify actors by user throughout — the controlled-drug custody chain is all
    /// <c>…ByUserId</c> — and the alternative means inventing an employee record for whoever happens
    /// to hold a wheelchair.
    /// </summary>
    public Guid? CustodianUserId { get; private set; }

    public DateOnly? WarrantyExpiresOn { get; private set; }

    /// <summary>When it entered service. Null while it is received but not yet commissioned.</summary>
    public DateOnly? CommissionedOn { get; private set; }

    public DateOnly? DecommissionedOn { get; private set; }

    public Guid? SupplierId { get; private set; }

    /// <summary>
    /// The invoice or receipt line this came from, kept so a unit can be traced back to what was
    /// paid for it — and so the same line cannot be converted into units twice.
    /// </summary>
    public Guid? SourceDocumentLineId { get; private set; }

    /// <summary>
    /// The Billing <c>FixedAsset</c> this is capitalised as, or null when it is tracked but not
    /// capitalised. See the type remarks for why this is optional.
    /// </summary>
    public Guid? FixedAssetId { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>Whether it can be used on a patient today.</summary>
    public bool IsAvailableForUse => Status == EquipmentStatus.InService;

    /// <summary>
    /// Whether it has left service permanently. Note <see cref="EquipmentStatus.Lost"/> is not
    /// included: a device nobody can find is an open question, and should keep showing up in the
    /// lists that prompt someone to look for it.
    /// </summary>
    public bool IsClosed => Status is EquipmentStatus.Retired or EquipmentStatus.Scrapped;

    private EquipmentUnit()
    {
    }

    public static EquipmentUnit Create(
        Guid itemId,
        string assetTag,
        string? serialNumber = null,
        Guid? facilityId = null,
        Guid? orgUnitId = null,
        Guid? roomId = null,
        Guid? custodianUserId = null,
        DateOnly? warrantyExpiresOn = null,
        DateOnly? commissionedOn = null,
        Guid? supplierId = null,
        Guid? sourceDocumentLineId = null,
        Guid? fixedAssetId = null,
        string? notes = null)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("The catalogue item this is a unit of is required.", nameof(itemId));

        if (string.IsNullOrWhiteSpace(assetTag))
            throw new ArgumentException("An asset tag is required — it is what the sticker says.", nameof(assetTag));

        return new EquipmentUnit
        {
            ItemId = itemId,
            AssetTag = assetTag.Trim().ToUpperInvariant(),
            SerialNumber = string.IsNullOrWhiteSpace(serialNumber) ? null : serialNumber.Trim(),
            Status = EquipmentStatus.InService,
            FacilityId = facilityId,
            OrgUnitId = orgUnitId,
            RoomId = roomId,
            CustodianUserId = custodianUserId,
            WarrantyExpiresOn = warrantyExpiresOn,
            CommissionedOn = commissionedOn,
            SupplierId = supplierId,
            SourceDocumentLineId = sourceDocumentLineId,
            FixedAssetId = fixedAssetId,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
    }

    /// <summary>The details a technician or storekeeper corrects; never the tag, never the status.</summary>
    public void Update(
        string? serialNumber,
        DateOnly? warrantyExpiresOn,
        DateOnly? commissionedOn,
        Guid? supplierId,
        string? notes)
    {
        SerialNumber = string.IsNullOrWhiteSpace(serialNumber) ? null : serialNumber.Trim();
        WarrantyExpiresOn = warrantyExpiresOn;
        CommissionedOn = commissionedOn;
        SupplierId = supplierId;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    /// <summary>
    /// Moves it to a new working state.
    /// </summary>
    /// <remarks>
    /// Retiring or scrapping stamps <see cref="DecommissionedOn"/>, and bringing something back from
    /// either clears it — a device that returns to service was not decommissioned, whatever the
    /// record said in between. Any transition is otherwise allowed, including Lost back to InService,
    /// because equipment really does turn up again and refusing that would only teach people to
    /// create a second record for the same machine.
    /// </remarks>
    public void ChangeStatus(EquipmentStatus status, DateOnly asOf)
    {
        if (!Enum.IsDefined(status))
            throw new ArgumentOutOfRangeException(nameof(status), "Unknown equipment status.");

        if (status == Status)
            return;

        Status = status;

        if (status is EquipmentStatus.Retired or EquipmentStatus.Scrapped)
            DecommissionedOn = asOf;
        else
            DecommissionedOn = null;
    }

    /// <summary>
    /// Records where it now sits and who holds it. The assignment history is its own entity; this
    /// only keeps the current answer, so a list of equipment does not need a join to say where
    /// something is.
    /// </summary>
    /// <remarks>
    /// The facility travels with the placement rather than being set on its own. A device in a ward
    /// is in whatever facility that ward belongs to, and letting the two be set independently is how
    /// a record comes to claim a facility its own department is not in. The caller derives it from
    /// the org unit; this type only insists they move together.
    /// </remarks>
    public void PlaceAt(Guid? facilityId, Guid? orgUnitId, Guid? roomId, Guid? custodianUserId)
    {
        FacilityId = facilityId;
        OrgUnitId = orgUnitId;
        RoomId = roomId;
        CustodianUserId = custodianUserId;
    }

    /// <summary>Links it to the register row it was capitalised as.</summary>
    public void Capitalise(Guid fixedAssetId)
    {
        if (fixedAssetId == Guid.Empty)
            throw new ArgumentException("A fixed asset id is required.", nameof(fixedAssetId));

        if (FixedAssetId is not null && FixedAssetId != fixedAssetId)
            throw new InvalidOperationException(
                "This unit is already capitalised as a different fixed asset. Two register rows for one "
                + "machine would be counted twice.");

        FixedAssetId = fixedAssetId;
    }
}
