using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// A request to compound something (spec §33, §34): either a stock batch or a patient-specific
/// preparation. Pins the exact <see cref="CompoundingFormulaVersionId"/> at request time, so a recipe
/// published afterwards cannot silently change what was asked for.
/// </summary>
public sealed class CompoundingOrder : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid CompoundingFormulaVersionId { get; private set; }

    public Guid PharmacyLocationId { get; private set; }

    /// <summary>Set for a patient-specific preparation; null for a stock batch (spec §33).</summary>
    public Guid? PatientId { get; private set; }

    public Guid? EncounterId { get; private set; }

    /// <summary>The pharmacy order this preparation is for, when it fulfils one.</summary>
    public Guid? PharmacyOrderId { get; private set; }

    /// <summary>How much to make, in the formula's yield unit.</summary>
    public decimal RequestedQuantity { get; private set; }

    public CompoundingOrderStatus Status { get; private set; }

    public Guid RequestedByUserId { get; private set; }

    public DateTimeOffset RequestedAt { get; private set; }

    /// <summary>When the preparation is needed by -- drives the compounding queue's order.</summary>
    public DateTimeOffset? RequiredBy { get; private set; }

    /// <summary>Finished volume of a patient-specific admixture, in millilitres (spec §34).</summary>
    public decimal? TotalVolumeMl { get; private set; }

    /// <summary>Infusion rate in millilitres per hour, when the order specifies one (spec §34).</summary>
    public decimal? InfusionRateMlPerHour { get; private set; }

    /// <summary>Infusion duration in minutes, when the order specifies a duration instead of a rate.</summary>
    public int? InfusionDurationMinutes { get; private set; }

    /// <summary>When the preparation is to be administered -- what the beyond-use date has to cover.</summary>
    public DateTimeOffset? AdministerAt { get; private set; }

    public string? Notes { get; private set; }

    private CompoundingOrder()
    {
    }

    public static CompoundingOrder Create(
        string number,
        Guid compoundingFormulaVersionId,
        Guid pharmacyLocationId,
        decimal requestedQuantity,
        Guid requestedByUserId,
        DateTimeOffset requestedAt,
        Guid? patientId = null,
        Guid? encounterId = null,
        Guid? pharmacyOrderId = null,
        DateTimeOffset? requiredBy = null,
        string? notes = null,
        decimal? totalVolumeMl = null,
        decimal? infusionRateMlPerHour = null,
        int? infusionDurationMinutes = null,
        DateTimeOffset? administerAt = null)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("A compounding order number is required.", nameof(number));

        if (compoundingFormulaVersionId == Guid.Empty)
            throw new ArgumentException("A formula version is required.", nameof(compoundingFormulaVersionId));

        if (pharmacyLocationId == Guid.Empty)
            throw new ArgumentException("A pharmacy location is required.", nameof(pharmacyLocationId));

        if (requestedQuantity <= 0)
            throw new ArgumentException("Requested quantity must be greater than zero.", nameof(requestedQuantity));

        if (requestedByUserId == Guid.Empty)
            throw new ArgumentException("A requesting user is required.", nameof(requestedByUserId));

        // A patient-specific preparation without its patient is a batch, and the two are labelled and
        // released differently (spec §25, §33).
        if (pharmacyOrderId is not null && patientId is null)
            throw new ArgumentException("A preparation against a pharmacy order must name its patient.", nameof(patientId));

        if (totalVolumeMl is <= 0)
            throw new ArgumentException("Total volume must be greater than zero.", nameof(totalVolumeMl));

        if (infusionRateMlPerHour is <= 0)
            throw new ArgumentException("Infusion rate must be greater than zero.", nameof(infusionRateMlPerHour));

        if (infusionDurationMinutes is <= 0)
            throw new ArgumentException("Infusion duration must be greater than zero.", nameof(infusionDurationMinutes));

        return new CompoundingOrder
        {
            Number = number.Trim(),
            CompoundingFormulaVersionId = compoundingFormulaVersionId,
            PharmacyLocationId = pharmacyLocationId,
            PatientId = patientId,
            EncounterId = encounterId,
            PharmacyOrderId = pharmacyOrderId,
            RequestedQuantity = requestedQuantity,
            RequestedByUserId = requestedByUserId,
            RequestedAt = requestedAt,
            RequiredBy = requiredBy,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            TotalVolumeMl = totalVolumeMl,
            InfusionRateMlPerHour = infusionRateMlPerHour,
            InfusionDurationMinutes = infusionDurationMinutes,
            AdministerAt = administerAt,
            Status = CompoundingOrderStatus.Requested,
        };
    }

    public void MarkInPreparation()
    {
        if (Status is not CompoundingOrderStatus.Requested)
            throw new InvalidOperationException($"A compounding order in status '{Status}' cannot start preparation.");

        Status = CompoundingOrderStatus.InPreparation;
    }

    public void MarkCompleted()
    {
        if (Status is not CompoundingOrderStatus.InPreparation)
            throw new InvalidOperationException($"A compounding order in status '{Status}' cannot be completed.");

        Status = CompoundingOrderStatus.Completed;
    }

    /// <summary>
    /// Returns the order to the queue when a preparation is rejected. The rejected preparation is
    /// kept; the order is simply not satisfied yet (spec §33 rework path).
    /// </summary>
    public void ReturnToQueue()
    {
        if (Status is CompoundingOrderStatus.Completed or CompoundingOrderStatus.Cancelled)
            throw new InvalidOperationException($"A compounding order in status '{Status}' cannot return to the queue.");

        Status = CompoundingOrderStatus.Requested;
    }

    public void Cancel()
    {
        if (Status is CompoundingOrderStatus.Completed)
            throw new InvalidOperationException("A completed compounding order cannot be cancelled.");

        Status = CompoundingOrderStatus.Cancelled;
    }

    public bool IsPatientSpecific => PatientId is not null;
}
