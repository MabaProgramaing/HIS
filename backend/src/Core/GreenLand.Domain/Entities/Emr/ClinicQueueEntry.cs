using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

public enum ClinicQueueSource
{
    /// <summary>Checked in against a booked appointment.</summary>
    Appointment,

    /// <summary>Arrived without an appointment.</summary>
    WalkIn,
}

/// <summary>Who is seen first. Ordered: a higher value is called before a lower one.</summary>
public enum ClinicQueuePriority
{
    Normal = 0,

    /// <summary>Elderly, pregnant, disabled, small children -- seen ahead of the normal queue.</summary>
    Priority = 1,

    /// <summary>Needs the doctor now; ahead of everyone waiting.</summary>
    Urgent = 2,
}

public enum ClinicQueueStatus
{
    /// <summary>In the waiting room.</summary>
    Waiting,

    /// <summary>Called to the room; not yet in.</summary>
    Called,

    /// <summary>With the doctor.</summary>
    InConsultation,

    Completed,

    /// <summary>Called and did not answer; can be put back in the queue.</summary>
    Skipped,

    /// <summary>Left the clinic without being seen.</summary>
    Left,
}

/// <summary>
/// One patient's place in a doctor's queue for one clinic day: the ticket the waiting room screen calls,
/// and the times that make waiting measurable (arrived, called, seen, done).
///
/// <para>
/// Tickets are numbered per doctor per clinic day, in order of arrival, whatever the source: the number
/// is what the patient holds, not their place in line. Their place is <see cref="SortKey"/>: priority
/// first, then the time they are due -- arrival for a walk-in, the later of arrival and appointment time
/// for a booked patient, so arriving early for a 10:00 appointment does not jump the 9:30 walk-ins.
/// </para>
/// </summary>
public sealed class ClinicQueueEntry : AuditableEntity
{
    public DateOnly ClinicDate { get; private set; }

    public Guid ProviderId { get; private set; }

    public Guid DepartmentItemId { get; private set; }

    public string Department { get; private set; } = null!;

    public Guid PatientId { get; private set; }

    public Guid? AppointmentId { get; private set; }

    public DateTimeOffset? AppointmentStartAt { get; private set; }

    public ClinicQueueSource Source { get; private set; }

    public ClinicQueuePriority Priority { get; private set; }

    public int TicketNumber { get; private set; }

    public ClinicQueueStatus Status { get; private set; }

    public DateTimeOffset ArrivedAt { get; private set; }

    public DateTimeOffset? CalledAt { get; private set; }

    /// <summary>How many times the patient has been called (a recall counts again).</summary>
    public int CallCount { get; private set; }

    /// <summary>Coded consultation room ("clinic-room" catalog) the patient was last called to.</summary>
    public Guid? RoomItemId { get; private set; }

    public string? Room { get; private set; }

    public DateTimeOffset? StartedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public Guid? EncounterId { get; private set; }

    private ClinicQueueEntry()
    {
    }

    public static ClinicQueueEntry Join(
        DateOnly clinicDate,
        Guid providerId,
        Guid departmentItemId,
        string department,
        Guid patientId,
        int ticketNumber,
        DateTimeOffset arrivedAt,
        ClinicQueuePriority priority = ClinicQueuePriority.Normal,
        Guid? appointmentId = null,
        DateTimeOffset? appointmentStartAt = null)
    {
        if (providerId == Guid.Empty)
            throw new ArgumentException("A doctor is required.", nameof(providerId));

        if (patientId == Guid.Empty)
            throw new ArgumentException("A patient is required.", nameof(patientId));

        if (departmentItemId == Guid.Empty || string.IsNullOrWhiteSpace(department))
            throw new ArgumentException("A department is required.", nameof(departmentItemId));

        if (ticketNumber < 1)
            throw new ArgumentOutOfRangeException(nameof(ticketNumber));

        if (appointmentId is not null && appointmentStartAt is null)
            throw new ArgumentException("An appointment's time is required with it.", nameof(appointmentStartAt));

        return new ClinicQueueEntry
        {
            ClinicDate = clinicDate,
            ProviderId = providerId,
            DepartmentItemId = departmentItemId,
            Department = department.Trim(),
            PatientId = patientId,
            AppointmentId = appointmentId,
            AppointmentStartAt = appointmentStartAt,
            Source = appointmentId is null ? ClinicQueueSource.WalkIn : ClinicQueueSource.Appointment,
            Priority = priority,
            TicketNumber = ticketNumber,
            Status = ClinicQueueStatus.Waiting,
            ArrivedAt = arrivedAt,
        };
    }

    /// <summary>Still in the clinic and not yet finished with.</summary>
    public bool IsActive => Status is ClinicQueueStatus.Waiting or ClinicQueueStatus.Called or ClinicQueueStatus.InConsultation;

    /// <summary>The time the patient is due to be seen, which orders the queue within a priority.</summary>
    public DateTimeOffset DueAt => AppointmentStartAt is { } start && start > ArrivedAt ? start : ArrivedAt;

    /// <summary>Queue order: higher priority first, then due time, then ticket.</summary>
    public (int, DateTimeOffset, int) SortKey => (-(int)Priority, DueAt, TicketNumber);

    /// <summary>Calls (or recalls) the patient to a room.</summary>
    public void Call(DateTimeOffset at, Guid? roomItemId, string? room)
    {
        if (Status is not (ClinicQueueStatus.Waiting or ClinicQueueStatus.Called or ClinicQueueStatus.Skipped))
            throw new InvalidOperationException($"A {Status} patient cannot be called.");

        Status = ClinicQueueStatus.Called;
        CalledAt = at;
        CallCount++;

        if (roomItemId is not null)
        {
            RoomItemId = roomItemId;
            Room = string.IsNullOrWhiteSpace(room) ? null : room.Trim();
        }
    }

    /// <summary>With the doctor; the visit opened for it is linked when known.</summary>
    public void Start(DateTimeOffset at, Guid? encounterId = null)
    {
        if (Status is not (ClinicQueueStatus.Waiting or ClinicQueueStatus.Called))
            throw new InvalidOperationException($"A {Status} patient cannot start a consultation.");

        // Seen without being called through the screen (the doctor walked out and fetched them).
        CalledAt ??= at;
        Status = ClinicQueueStatus.InConsultation;
        StartedAt = at;
        EncounterId = encounterId ?? EncounterId;
    }

    public void LinkEncounter(Guid encounterId)
    {
        if (encounterId == Guid.Empty)
            throw new ArgumentException("The visit is required.", nameof(encounterId));

        EncounterId = encounterId;
    }

    public void Complete(DateTimeOffset at)
    {
        if (Status != ClinicQueueStatus.InConsultation)
            throw new InvalidOperationException($"Only a patient in consultation can be finished; this one is {Status}.");

        Status = ClinicQueueStatus.Completed;
        CompletedAt = at;
    }

    /// <summary>Called and did not come; stays on the list to be put back when they turn up.</summary>
    public void Skip()
    {
        if (Status is not (ClinicQueueStatus.Waiting or ClinicQueueStatus.Called))
            throw new InvalidOperationException($"A {Status} patient cannot be skipped.");

        Status = ClinicQueueStatus.Skipped;
    }

    /// <summary>A skipped patient turned up: back in the queue at the place their ticket gives them.</summary>
    public void Requeue()
    {
        if (Status != ClinicQueueStatus.Skipped)
            throw new InvalidOperationException($"Only a skipped patient can be put back; this one is {Status}.");

        Status = ClinicQueueStatus.Waiting;
    }

    public void Leave(DateTimeOffset at)
    {
        if (Status is not (ClinicQueueStatus.Waiting or ClinicQueueStatus.Called or ClinicQueueStatus.Skipped))
            throw new InvalidOperationException($"A {Status} patient cannot be marked as left.");

        Status = ClinicQueueStatus.Left;
        CompletedAt = at;
    }

    public void SetPriority(ClinicQueuePriority priority)
    {
        if (!IsActive)
            throw new InvalidOperationException($"A {Status} patient's priority cannot change.");

        Priority = priority;
    }
}
