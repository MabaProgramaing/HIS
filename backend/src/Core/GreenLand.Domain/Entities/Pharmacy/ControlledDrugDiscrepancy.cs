using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Pharmacy;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// A controlled-drug variance and its investigation (spec §22). Never deleted and never quietly
/// closed: it is investigated, optionally escalated, and resolved with a reason and an owner, and the
/// whole trail stays.
///
/// Escalation publishes an event for the shared workflow platform to route; there is no approval
/// chain here, because the platform owns who investigates and under what SLA (spec §3.1).
/// </summary>
public sealed class ControlledDrugDiscrepancy : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid ControlledDrugReconciliationId { get; private set; }

    public Guid PharmacyLocationId { get; private set; }

    public Guid MedicationConceptId { get; private set; }

    /// <summary>Counted minus expected. Negative is a shortfall.</summary>
    public decimal Variance { get; private set; }

    public ControlledDiscrepancyStatus Status { get; private set; }

    public Guid RaisedByUserId { get; private set; }

    public DateTimeOffset RaisedAt { get; private set; }

    /// <summary>The person accountable for the investigation.</summary>
    public Guid? OwnerUserId { get; private set; }

    /// <summary>Coded resolution reason ("reason-controlled-discrepancy" catalog, structured-data policy).</summary>
    public Guid? ResolutionReasonItemId { get; private set; }

    /// <summary>What the investigation found, in the investigator's words.</summary>
    public string? Findings { get; private set; }

    /// <summary>Reference to supporting evidence held in enterprise storage (spec §44).</summary>
    public string? EvidenceReference { get; private set; }

    public Guid? ResolvedByUserId { get; private set; }

    public DateTimeOffset? ResolvedAt { get; private set; }

    /// <summary>Set when the variance was escalated for compliance/security review.</summary>
    public DateTimeOffset? EscalatedAt { get; private set; }

    private ControlledDrugDiscrepancy()
    {
    }

    public static ControlledDrugDiscrepancy Create(
        string number,
        Guid controlledDrugReconciliationId,
        Guid pharmacyLocationId,
        Guid medicationConceptId,
        decimal variance,
        Guid raisedByUserId,
        DateTimeOffset raisedAt)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("A discrepancy number is required.", nameof(number));

        if (variance == 0)
            throw new ArgumentException("A discrepancy needs a non-zero variance.", nameof(variance));

        if (raisedByUserId == Guid.Empty)
            throw new ArgumentException("A raising user is required.", nameof(raisedByUserId));

        var discrepancy = new ControlledDrugDiscrepancy
        {
            Number = number.Trim(),
            ControlledDrugReconciliationId = controlledDrugReconciliationId,
            PharmacyLocationId = pharmacyLocationId,
            MedicationConceptId = medicationConceptId,
            Variance = variance,
            RaisedByUserId = raisedByUserId,
            RaisedAt = raisedAt,
            Status = ControlledDiscrepancyStatus.Open,
        };

        discrepancy.AddDomainEvent(new ControlledDrugDiscrepancyOpenedDomainEvent(
            discrepancy.Id, discrepancy.Number, controlledDrugReconciliationId, pharmacyLocationId, medicationConceptId, variance, raisedByUserId));

        return discrepancy;
    }

    public void AssignOwner(Guid ownerUserId)
    {
        if (Status is ControlledDiscrepancyStatus.Resolved)
            throw new InvalidOperationException("A resolved discrepancy cannot be reassigned.");

        if (ownerUserId == Guid.Empty)
            throw new ArgumentException("An owner is required.", nameof(ownerUserId));

        OwnerUserId = ownerUserId;
        Status = ControlledDiscrepancyStatus.UnderInvestigation;
    }

    /// <summary>Marks the variance as needing compliance/security attention beyond the pharmacy (spec §22).</summary>
    public void Escalate(DateTimeOffset escalatedAt)
    {
        if (Status is ControlledDiscrepancyStatus.Resolved)
            throw new InvalidOperationException("A resolved discrepancy cannot be escalated.");

        Status = ControlledDiscrepancyStatus.Escalated;
        EscalatedAt = escalatedAt;
    }

    /// <summary>
    /// Closes the investigation. A coded reason and findings are both required: "resolved" with
    /// nothing behind it is exactly the outcome the register is meant to make impossible.
    ///
    /// <paramref name="countedByUserId"/> is the person whose count produced the variance. They may
    /// not close it (spec §47): the counter explaining their own discrepancy is the count checking
    /// itself, which is the one thing a controlled-drug register exists to prevent.
    /// </summary>
    public void Resolve(
        Guid resolutionReasonItemId, string findings, Guid resolvedByUserId, DateTimeOffset resolvedAt,
        string? evidenceReference = null, Guid? countedByUserId = null)
    {
        if (Status is ControlledDiscrepancyStatus.Resolved)
            throw new InvalidOperationException("This discrepancy is already resolved.");

        if (resolutionReasonItemId == Guid.Empty)
            throw new ArgumentException("A coded resolution reason is required.", nameof(resolutionReasonItemId));

        if (string.IsNullOrWhiteSpace(findings))
            throw new ArgumentException("The investigation's findings are required.", nameof(findings));

        if (countedByUserId is { } counter && counter == resolvedByUserId)
        {
            throw new ArgumentException(
                "The person who did the count cannot close its own discrepancy.", nameof(resolvedByUserId));
        }

        Status = ControlledDiscrepancyStatus.Resolved;
        ResolutionReasonItemId = resolutionReasonItemId;
        Findings = findings.Trim();
        EvidenceReference = string.IsNullOrWhiteSpace(evidenceReference) ? null : evidenceReference.Trim();
        ResolvedByUserId = resolvedByUserId;
        ResolvedAt = resolvedAt;
    }

    /// <summary>A shortfall is the one that needs explaining hardest; a surplus still needs explaining.</summary>
    public bool IsShortfall => Variance < 0;

    public bool IsResolved => Status is ControlledDiscrepancyStatus.Resolved;
}
