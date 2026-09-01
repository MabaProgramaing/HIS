using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// Its own aggregate root keyed by PatientId (not a child collection on Patient) — see
/// PHASE_1_BLUEPRINT.md §3 for why every clinical aggregate is queried independently rather
/// than loaded as part of the patient graph.
/// </summary>
public sealed class Encounter : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public EncounterType EncounterType { get; private set; }

    public EncounterStatus Status { get; private set; }

    /// <summary>
    /// The reason as recorded text. New visits derive it from a "visit-reason" catalog entry chosen
    /// by autocomplete rather than from typing, so the wording is controlled even though the column
    /// itself is still text.
    ///
    /// The structured ReasonItemId that should sit beside this is not here yet -- see
    /// docs/backend/Emr/CLINICAL_AREA_REFACTOR.md.
    /// </summary>
    public string Reason { get; private set; } = null!;

    public string? ChiefComplaint { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    /// <summary>
    /// The facility name as recorded. Still required and still stored, because every existing
    /// encounter has one and reports read it -- but new visits derive it from the catalog entry
    /// rather than from typing.
    /// </summary>
    public string Facility { get; private set; } = null!;

    /// <summary>
    /// The facility as a catalog entry ("facility"). A hospital has a fixed, short list of sites and
    /// they were being retyped on every single visit -- which is both the slowest part of opening a
    /// visit and the reason the same site appears under four spellings in any report that groups by
    /// it (structured-data policy; spec §7).
    /// </summary>
    public Guid? FacilityItemId { get; private set; }

    /// <summary>
    /// The department as free text. Kept for the encounters recorded before departments became
    /// reference data -- it is never written by new code, and reading it is how those rows still
    /// display something.
    /// </summary>
    public string? Department { get; private set; }

    /// <summary>
    /// The department this encounter belongs to ("department" catalog). Structured because the whole
    /// point of asking is to be able to answer "show me today's orthopaedics visits", which a typed
    /// string cannot do -- "Ortho", "orthopedics" and "العظام" are the same department to a human and
    /// three departments to a query (structured-data policy; spec §7).
    /// </summary>
    public Guid? DepartmentItemId { get; private set; }

    public Guid? ProviderId { get; private set; }

    public string? Location { get; private set; }

    public EncounterDispositionType? Disposition { get; private set; }

    public string? DispositionNotes { get; private set; }

    private Encounter()
    {
    }

    public static Encounter Create(
        Guid patientId,
        EncounterType encounterType,
        string reason,
        string facility,
        DateTimeOffset startedAt,
        string? chiefComplaint = null,
        string? department = null,
        Guid? providerId = null,
        string? location = null,
        Guid? departmentItemId = null,
        Guid? facilityItemId = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Encounter reason is required.", nameof(reason));

        if (string.IsNullOrWhiteSpace(facility))
            throw new ArgumentException("Facility is required.", nameof(facility));

        var encounter = new Encounter
        {
            PatientId = patientId,
            EncounterType = encounterType,
            Status = EncounterStatus.InProgress,
            Reason = reason.Trim(),
            ChiefComplaint = string.IsNullOrWhiteSpace(chiefComplaint) ? null : chiefComplaint.Trim(),
            StartedAt = startedAt,
            Facility = facility.Trim(),
            Department = string.IsNullOrWhiteSpace(department) ? null : department.Trim(),
            DepartmentItemId = departmentItemId,
            FacilityItemId = facilityItemId,
            ProviderId = providerId,
            Location = string.IsNullOrWhiteSpace(location) ? null : location.Trim(),
        };

        encounter.AddDomainEvent(new EncounterOpenedDomainEvent(encounter.Id, encounter.PatientId, encounter.EncounterType, encounter.Reason, encounter.StartedAt));

        return encounter;
    }

    public void Complete(DateTimeOffset endedAt, EncounterDispositionType? disposition = null, string? dispositionNotes = null)
    {
        if (Status is not EncounterStatus.InProgress and not EncounterStatus.Planned)
            throw new InvalidOperationException($"Cannot complete an encounter in '{Status}' status.");

        if (endedAt < StartedAt)
            throw new ArgumentException("Encounter end time cannot precede its start time.", nameof(endedAt));

        Status = EncounterStatus.Completed;
        EndedAt = endedAt;
        Disposition = disposition;
        DispositionNotes = string.IsNullOrWhiteSpace(dispositionNotes) ? null : dispositionNotes.Trim();

        AddDomainEvent(new EncounterCompletedDomainEvent(Id, PatientId, endedAt, disposition, DispositionNotes));
    }

    public void Transfer(string? department, string? location, string reason, DateTimeOffset transferredAt)
    {
        if (Status != EncounterStatus.InProgress)
            throw new InvalidOperationException($"Cannot transfer an encounter in '{Status}' status.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A transfer reason is required.", nameof(reason));

        var normalizedDepartment = string.IsNullOrWhiteSpace(department) ? null : department.Trim();
        var normalizedLocation = string.IsNullOrWhiteSpace(location) ? null : location.Trim();

        if (normalizedDepartment == Department && normalizedLocation == Location)
            throw new ArgumentException("A transfer must change the department or location.", nameof(department));

        var fromDepartment = Department;
        var fromLocation = Location;

        Department = normalizedDepartment;
        Location = normalizedLocation;

        AddDomainEvent(new EncounterTransferredDomainEvent(Id, PatientId, fromDepartment, Department, fromLocation, Location, reason.Trim(), transferredAt));
    }

    public void Cancel(string reason)
    {
        if (Status == EncounterStatus.Completed)
            throw new InvalidOperationException("Cannot cancel an encounter that has already been completed.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A cancellation reason is required.", nameof(reason));

        Status = EncounterStatus.Cancelled;
        EndedAt = DateTimeOffset.UtcNow;

        AddDomainEvent(new EncounterCancelledDomainEvent(Id, PatientId, reason.Trim()));
    }
}
