using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Pharmacy;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// A declared shortage of a medication (spec §40).
///
/// This is a governance record, not a stock reading. Inventory already knows how many units are on the
/// shelf; what it cannot know is that the supplier has stopped shipping, that the constraint applies
/// only to one site, or that the pharmacy has decided to restrict the medication until it eases. That
/// decision is what this row holds, and it is what the shortage board and the substitution rules act
/// on.
///
/// Scoped to a concept, optionally narrowed to one product and one pharmacy location: "no stock of
/// this brand at the outpatient pharmacy" and "this molecule is unobtainable anywhere" are different
/// facts and are recorded as different rows.
/// </summary>
public sealed class MedicationShortage : AuditableEntity
{
    public Guid MedicationConceptId { get; private set; }

    /// <summary>Narrows the shortage to one product; null means the whole concept.</summary>
    public Guid? MedicationProductId { get; private set; }

    /// <summary>Narrows the shortage to one site; null means every pharmacy location.</summary>
    public Guid? PharmacyLocationId { get; private set; }

    public ShortageSeverity Severity { get; private set; }

    public DateOnly StartDate { get; private set; }

    /// <summary>Set when the shortage is resolved; a shortage with an end date is history, not a warning.</summary>
    public DateOnly? EndDate { get; private set; }

    public DateOnly? ExpectedResolutionDate { get; private set; }

    /// <summary>Why it is short ("reason-medication-shortage" catalog).</summary>
    public Guid ReasonItemId { get; private set; }

    /// <summary>Where the information came from — a supplier notice, a regulator bulletin, the store.</summary>
    public string? Source { get; private set; }

    /// <summary>What the pharmacy wants prescribers and staff to do about it. Genuine narrative.</summary>
    public string? Guidance { get; private set; }

    public Guid DeclaredByUserId { get; private set; }

    public DateTimeOffset DeclaredAt { get; private set; }

    public Guid? ResolvedByUserId { get; private set; }

    public DateTimeOffset? ResolvedAt { get; private set; }

    private MedicationShortage()
    {
    }

    public static MedicationShortage Declare(
        Guid medicationConceptId,
        ShortageSeverity severity,
        DateOnly startDate,
        Guid reasonItemId,
        Guid declaredByUserId,
        DateTimeOffset declaredAt,
        Guid? medicationProductId = null,
        Guid? pharmacyLocationId = null,
        DateOnly? expectedResolutionDate = null,
        string? source = null,
        string? guidance = null)
    {
        if (medicationConceptId == Guid.Empty)
            throw new ArgumentException("A medication is required.", nameof(medicationConceptId));

        if (reasonItemId == Guid.Empty)
            throw new ArgumentException("A coded shortage reason is required.", nameof(reasonItemId));

        if (declaredByUserId == Guid.Empty)
            throw new ArgumentException("A declaring pharmacist is required.", nameof(declaredByUserId));

        if (expectedResolutionDate is { } expected && expected < startDate)
            throw new ArgumentException("A shortage cannot be expected to resolve before it starts.", nameof(expectedResolutionDate));

        var shortage = new MedicationShortage
        {
            MedicationConceptId = medicationConceptId,
            MedicationProductId = medicationProductId,
            PharmacyLocationId = pharmacyLocationId,
            Severity = severity,
            StartDate = startDate,
            ReasonItemId = reasonItemId,
            ExpectedResolutionDate = expectedResolutionDate,
            Source = Trimmed(source),
            Guidance = Trimmed(guidance),
            DeclaredByUserId = declaredByUserId,
            DeclaredAt = declaredAt,
        };

        shortage.AddDomainEvent(new MedicationShortageDeclaredDomainEvent(
            shortage.Id, medicationConceptId, medicationProductId, pharmacyLocationId, severity.ToString(), startDate, expectedResolutionDate));

        return shortage;
    }

    /// <summary>Revises a live shortage. A resolved one is history and is not edited.</summary>
    public void Update(
        ShortageSeverity severity,
        Guid reasonItemId,
        DateOnly? expectedResolutionDate,
        string? source,
        string? guidance)
    {
        if (IsResolved)
            throw new InvalidOperationException("A resolved shortage cannot be edited. Declare a new one instead.");

        if (reasonItemId == Guid.Empty)
            throw new ArgumentException("A coded shortage reason is required.", nameof(reasonItemId));

        if (expectedResolutionDate is { } expected && expected < StartDate)
            throw new ArgumentException("A shortage cannot be expected to resolve before it starts.", nameof(expectedResolutionDate));

        Severity = severity;
        ReasonItemId = reasonItemId;
        ExpectedResolutionDate = expectedResolutionDate;
        Source = Trimmed(source);
        Guidance = Trimmed(guidance);
    }

    public void Resolve(Guid resolvedByUserId, DateTimeOffset resolvedAt, DateOnly endDate)
    {
        if (IsResolved)
            throw new InvalidOperationException("This shortage is already resolved.");

        if (endDate < StartDate)
            throw new ArgumentException("A shortage cannot end before it starts.", nameof(endDate));

        EndDate = endDate;
        ResolvedByUserId = resolvedByUserId;
        ResolvedAt = resolvedAt;
    }

    public bool IsResolved => EndDate is not null;

    /// <summary>Whether this shortage is in force on a given day, for a given location.</summary>
    public bool AppliesOn(DateOnly date, Guid? pharmacyLocationId) =>
        StartDate <= date
        && (EndDate is not { } end || end >= date)
        && (PharmacyLocationId is null || PharmacyLocationId == pharmacyLocationId);

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
