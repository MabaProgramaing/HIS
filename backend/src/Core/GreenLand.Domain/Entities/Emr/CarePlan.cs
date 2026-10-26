using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>Multidisciplinary care plan (spec §30). A living document -- RecordProgress mutates freely, unlike ClinicalNote's signed-and-amended pattern.</summary>
public sealed class CarePlan : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid? EncounterId { get; private set; }

    public string ProblemDescription { get; private set; } = null!;

    public string Goal { get; private set; } = null!;

    public string? Target { get; private set; }

    public string Intervention { get; private set; } = null!;

    public Guid? ResponsiblePersonId { get; private set; }

    /// <summary>The team as typed, for plans written before teams became reference data.</summary>
    public string? ResponsibleTeam { get; private set; }

    /// <summary>
    /// The team that owns this plan, as a department catalog entry. Structured so "which plans is
    /// orthopaedics carrying" is answerable -- with a typed team it is not.
    /// </summary>
    public Guid? ResponsibleTeamItemId { get; private set; }

    public DateOnly? PlannedDate { get; private set; }

    public DateOnly? ReviewDate { get; private set; }

    public string? Progress { get; private set; }

    public string? Outcome { get; private set; }

    public CarePlanStatus Status { get; private set; }

    /// <summary>
    /// A measurable goal on a standardized outcome instrument (<see cref="OutcomeInstruments"/>), e.g. Berg 45 by
    /// discharge: the chart follows the patient's scores against it. Null when the plan has no measured goal.
    /// </summary>
    public string? OutcomeInstrumentCode { get; private set; }

    public decimal? OutcomeTargetScore { get; private set; }

    public DateOnly? OutcomeTargetDate { get; private set; }

    public Guid CreatedByUserId { get; private set; }

    private CarePlan()
    {
    }

    public static CarePlan Create(
        Guid patientId,
        string problemDescription,
        string goal,
        string intervention,
        Guid createdByUserId,
        Guid? encounterId = null,
        string? target = null,
        Guid? responsiblePersonId = null,
        string? responsibleTeam = null,
        DateOnly? plannedDate = null,
        DateOnly? reviewDate = null,
        Guid? responsibleTeamItemId = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(problemDescription))
            throw new ArgumentException("Problem description is required.", nameof(problemDescription));

        if (string.IsNullOrWhiteSpace(goal))
            throw new ArgumentException("Goal is required.", nameof(goal));

        if (string.IsNullOrWhiteSpace(intervention))
            throw new ArgumentException("Intervention is required.", nameof(intervention));

        if (createdByUserId == Guid.Empty)
            throw new ArgumentException("Creator is required.", nameof(createdByUserId));

        var carePlan = new CarePlan
        {
            PatientId = patientId,
            EncounterId = encounterId,
            ProblemDescription = problemDescription.Trim(),
            Goal = goal.Trim(),
            Target = string.IsNullOrWhiteSpace(target) ? null : target.Trim(),
            Intervention = intervention.Trim(),
            ResponsiblePersonId = responsiblePersonId,
            ResponsibleTeam = string.IsNullOrWhiteSpace(responsibleTeam) ? null : responsibleTeam.Trim(),
            ResponsibleTeamItemId = responsibleTeamItemId,
            PlannedDate = plannedDate,
            ReviewDate = reviewDate,
            Status = CarePlanStatus.Active,
            CreatedByUserId = createdByUserId,
        };

        carePlan.AddDomainEvent(new CarePlanCreatedDomainEvent(carePlan.Id, carePlan.PatientId, carePlan.ProblemDescription));

        return carePlan;
    }

    /// <summary>Sets the measured goal: a score on the instrument's own scale, reached by an optional date.</summary>
    public void SetOutcomeTarget(OutcomeInstrument instrument, decimal targetScore, DateOnly? targetDate)
    {
        if (Status != CarePlanStatus.Active)
            throw new InvalidOperationException($"Cannot change the goal of a care plan in status '{Status}'.");

        if (!instrument.HasTotal)
            throw new ArgumentException(
                $"{instrument.ShortName} grades each muscle group separately and has no total to set a goal on.", nameof(instrument));

        if (targetScore < instrument.Min || targetScore > instrument.Max)
            throw new ArgumentException(
                $"A {instrument.ShortName} target is between {instrument.Min} and {instrument.Max}.", nameof(targetScore));

        OutcomeInstrumentCode = instrument.Code;
        OutcomeTargetScore = targetScore;
        OutcomeTargetDate = targetDate;
    }

    public void ClearOutcomeTarget()
    {
        if (Status != CarePlanStatus.Active)
            throw new InvalidOperationException($"Cannot change the goal of a care plan in status '{Status}'.");

        OutcomeInstrumentCode = null;
        OutcomeTargetScore = null;
        OutcomeTargetDate = null;
    }

    /// <summary>Whether a score meets the measured goal (at or above it, or at or below it for a timed test).</summary>
    public static bool Meets(OutcomeInstrument instrument, decimal score, decimal target) =>
        instrument.HigherIsBetter ? score >= target : score <= target;

    public void RecordProgress(string progress)
    {
        if (string.IsNullOrWhiteSpace(progress))
            throw new ArgumentException("Progress is required.", nameof(progress));

        if (Status != CarePlanStatus.Active)
            throw new InvalidOperationException($"Cannot record progress on a care plan in status '{Status}'.");

        Progress = progress.Trim();
    }

    public void Close(CarePlanStatus status, string? outcome)
    {
        if (Status != CarePlanStatus.Active)
            throw new InvalidOperationException($"Cannot close a care plan in status '{Status}'.");

        if (status == CarePlanStatus.Active)
            throw new ArgumentException("A care plan cannot be closed into the Active status.", nameof(status));

        Status = status;
        Outcome = string.IsNullOrWhiteSpace(outcome) ? null : outcome.Trim();

        AddDomainEvent(new CarePlanClosedDomainEvent(Id, PatientId, status));
    }
}
