using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// The number a patient waits on (spec §13; HIS-084). Its whole reason for existing is that a
/// waiting-area screen may not show who is being treated for what: the ticket is a public-safe
/// handle on an order, issued at the counter and read out on the board.
///
/// It carries no status of its own. Where an order stands is
/// <see cref="PharmacyOrderStatus"/> and nothing else -- a second state machine over the same
/// fulfilment would be two answers to one question, and the one on the public screen would be the
/// stale one.
/// </summary>
public sealed class PickupTicket : AuditableEntity
{
    public Guid PharmacyOrderId { get; private set; }

    public Guid PharmacyLocationId { get; private set; }

    /// <summary>What the screen shows, e.g. <c>OPD-042</c>. Short enough to read across a room.</summary>
    public string TicketNumber { get; private set; } = null!;

    /// <summary>The day it belongs to. Numbers restart daily, which is what keeps them short.</summary>
    public DateOnly IssuedOn { get; private set; }

    /// <summary>Position within the day at this location; the uniqueness that stops two patients sharing a number.</summary>
    public int DailyOrdinal { get; private set; }

    public DateTimeOffset IssuedAt { get; private set; }

    /// <summary>When the counter last called this number, so the board can highlight it and the patient knows it is their turn.</summary>
    public DateTimeOffset? CalledAt { get; private set; }

    public DateTimeOffset? CollectedAt { get; private set; }

    private PickupTicket()
    {
    }

    public static PickupTicket Issue(
        Guid pharmacyOrderId,
        Guid pharmacyLocationId,
        string locationCode,
        int dailyOrdinal,
        DateTimeOffset issuedAt)
    {
        if (pharmacyOrderId == Guid.Empty)
            throw new ArgumentException("A pharmacy order is required.", nameof(pharmacyOrderId));

        if (pharmacyLocationId == Guid.Empty)
            throw new ArgumentException("A pharmacy location is required.", nameof(pharmacyLocationId));

        if (string.IsNullOrWhiteSpace(locationCode))
            throw new ArgumentException("A location code is required.", nameof(locationCode));

        if (dailyOrdinal < 1)
            throw new ArgumentException("Tickets are numbered from one.", nameof(dailyOrdinal));

        return new PickupTicket
        {
            PharmacyOrderId = pharmacyOrderId,
            PharmacyLocationId = pharmacyLocationId,
            TicketNumber = $"{locationCode.Trim().ToUpperInvariant()}-{dailyOrdinal:D3}",
            IssuedOn = DateOnly.FromDateTime(issuedAt.UtcDateTime),
            DailyOrdinal = dailyOrdinal,
            IssuedAt = issuedAt,
        };
    }

    public void Call(DateTimeOffset at) => CalledAt = at;

    public void Collect(DateTimeOffset at) => CollectedAt = at;
}

/// <summary>Who actually took the medicine away (spec §13 "patient signature/acknowledgement reference").</summary>
public enum HandoverRecipientKind
{
    Patient = 1,

    /// <summary>A family member, carer or anyone the patient sent; the relationship is recorded.</summary>
    Representative = 2,

    /// <summary>A courier or ward runner collecting on the patient's behalf.</summary>
    Courier = 3,
}

/// <summary>
/// The hand-over at the counter (spec §13; HIS-084): who took it, how they were identified, and the
/// reference of whatever signature was captured.
///
/// It is its own row rather than more columns on <see cref="Dispense"/> because the ward hand-off
/// already there answers a different question -- "did it leave the pharmacy, and which member of
/// staff took it" -- and an outpatient hand-over is to somebody who is not a system user at all.
/// The identification type and the relationship are coded reference data, never typed prose: "how
/// was this person identified" has to be countable when somebody asks how a controlled medicine
/// left the building.
/// </summary>
public sealed class DispenseHandover : AuditableEntity
{
    public Guid DispenseId { get; private set; }

    public Guid PatientId { get; private set; }

    public HandoverRecipientKind RecipientKind { get; private set; }

    /// <summary>The name as given. Genuine narrative: a person's name is not reference data.</summary>
    public string RecipientName { get; private set; } = null!;

    /// <summary>What was checked -- national id, passport, hospital card -- from the coded list.</summary>
    public Guid? IdentificationTypeItemId { get; private set; }

    /// <summary>The number or reference on whatever was checked.</summary>
    public string? IdentificationReference { get; private set; }

    /// <summary>How the recipient is related to the patient, from the coded list. Null when the patient came themselves.</summary>
    public Guid? RelationshipItemId { get; private set; }

    /// <summary>
    /// The stored signature or acknowledgement document. A reference only: pharmacy does not hold
    /// the image, and HIS-092's document service is not here yet, so this is the handle to it.
    /// </summary>
    public string? SignatureDocumentReference { get; private set; }

    public DateTimeOffset HandedOverAt { get; private set; }

    public Guid HandedOverByUserId { get; private set; }

    public string? Notes { get; private set; }

    private DispenseHandover()
    {
    }

    public static DispenseHandover Create(
        Guid dispenseId,
        Guid patientId,
        HandoverRecipientKind recipientKind,
        string recipientName,
        DateTimeOffset handedOverAt,
        Guid handedOverByUserId,
        Guid? identificationTypeItemId = null,
        string? identificationReference = null,
        Guid? relationshipItemId = null,
        string? signatureDocumentReference = null,
        string? notes = null)
    {
        if (dispenseId == Guid.Empty)
            throw new ArgumentException("A dispense is required.", nameof(dispenseId));

        if (patientId == Guid.Empty)
            throw new ArgumentException("A patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(recipientName))
            throw new ArgumentException("The person taking the medicine is named.", nameof(recipientName));

        if (handedOverByUserId == Guid.Empty)
            throw new ArgumentException("The member of staff handing over is required.", nameof(handedOverByUserId));

        // Somebody collecting for the patient has to be identified and their relationship recorded.
        // The patient themselves is already identified by the encounter they are standing in.
        if (recipientKind is not HandoverRecipientKind.Patient)
        {
            if (identificationTypeItemId is null)
                throw new ArgumentException("A representative is identified before the medicine goes with them.", nameof(identificationTypeItemId));

            if (string.IsNullOrWhiteSpace(identificationReference))
                throw new ArgumentException("Record the identification reference that was checked.", nameof(identificationReference));

            if (relationshipItemId is null && recipientKind is HandoverRecipientKind.Representative)
                throw new ArgumentException("Record how the representative is related to the patient.", nameof(relationshipItemId));
        }

        return new DispenseHandover
        {
            DispenseId = dispenseId,
            PatientId = patientId,
            RecipientKind = recipientKind,
            RecipientName = recipientName.Trim(),
            IdentificationTypeItemId = identificationTypeItemId,
            IdentificationReference = Trimmed(identificationReference),
            RelationshipItemId = relationshipItemId,
            SignatureDocumentReference = Trimmed(signatureDocumentReference),
            HandedOverAt = handedOverAt,
            HandedOverByUserId = handedOverByUserId,
            Notes = Trimmed(notes),
        };
    }

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
