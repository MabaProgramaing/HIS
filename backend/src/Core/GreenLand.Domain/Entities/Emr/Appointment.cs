using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

public enum AppointmentStatus
{
    /// <summary>Booked and not yet arrived.</summary>
    Booked,

    /// <summary>Arrived at reception and waiting; holds a queue number.</summary>
    CheckedIn,

    /// <summary>Seen: the visit (encounter) it led to is linked.</summary>
    Completed,

    Cancelled,

    /// <summary>The time passed and the patient never arrived.</summary>
    NoShow,
}

/// <summary>
/// A booked outpatient clinic appointment: a patient with a provider, for a department, at a time.
///
/// <para>
/// The lifecycle is the front desk's day: <c>Booked</c> → <c>CheckedIn</c> (arrival, queue number) →
/// <c>Completed</c> (the visit is opened and linked). <c>Cancelled</c> and <c>NoShow</c> end it without a
/// visit. Only a <c>Booked</c> appointment can move to another time.
/// </para>
///
/// <para>
/// <see cref="ClinicDate"/> is the appointment's day in clinic local time, fixed at booking. Instants are
/// stored in UTC, so without it "today's queue" would need the clinic's time zone at every read, and a
/// late-evening appointment would land on the wrong day.
/// </para>
/// </summary>
public sealed class Appointment : AuditableEntity
{
    public const int MaxNotesLength = 1000;

    public Guid PatientId { get; private set; }

    public Guid ProviderId { get; private set; }

    /// <summary>Coded department ("department" catalog); <see cref="Department"/> keeps the text snapshot.</summary>
    public Guid DepartmentItemId { get; private set; }

    public string Department { get; private set; } = null!;

    /// <summary>The weekly session the slot came from; null for a booking outside any session.</summary>
    public Guid? ClinicScheduleId { get; private set; }

    public DateTimeOffset StartAt { get; private set; }

    public DateTimeOffset EndAt { get; private set; }

    public DateOnly ClinicDate { get; private set; }

    /// <summary>Coded reason ("visit-reason" catalog); <see cref="Reason"/> keeps the text snapshot.</summary>
    public Guid? ReasonItemId { get; private set; }

    public string? Reason { get; private set; }

    /// <summary>Narrative booking note (policy: free text is for narrative only).</summary>
    public string? Notes { get; private set; }

    public AppointmentStatus Status { get; private set; }

    /// <summary>Order of arrival for this provider on <see cref="ClinicDate"/>, assigned at check-in.</summary>
    public int? QueueNumber { get; private set; }

    public DateTimeOffset? CheckedInAt { get; private set; }

    public Guid? EncounterId { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public Guid? CancellationReasonItemId { get; private set; }

    public string? CancellationReason { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    private Appointment()
    {
    }

    public static Appointment Book(
        Guid patientId,
        Guid providerId,
        Guid departmentItemId,
        string department,
        DateTimeOffset startAt,
        DateTimeOffset endAt,
        DateOnly clinicDate,
        Guid? clinicScheduleId = null,
        Guid? reasonItemId = null,
        string? reason = null,
        string? notes = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("A patient is required.", nameof(patientId));

        if (providerId == Guid.Empty)
            throw new ArgumentException("A provider is required.", nameof(providerId));

        if (departmentItemId == Guid.Empty || string.IsNullOrWhiteSpace(department))
            throw new ArgumentException("A department is required.", nameof(departmentItemId));

        var appointment = new Appointment
        {
            PatientId = patientId,
            ProviderId = providerId,
            DepartmentItemId = departmentItemId,
            Department = department.Trim(),
            ClinicScheduleId = clinicScheduleId,
            ReasonItemId = reasonItemId,
            Reason = Clean(reason),
            Notes = CleanNotes(notes),
            Status = AppointmentStatus.Booked,
        };

        appointment.SetTime(startAt, endAt, clinicDate);
        return appointment;
    }

    /// <summary>Whether this appointment still holds its slot (it blocks double booking).</summary>
    public bool HoldsSlot => Status is AppointmentStatus.Booked or AppointmentStatus.CheckedIn or AppointmentStatus.Completed;

    public void Reschedule(DateTimeOffset startAt, DateTimeOffset endAt, DateOnly clinicDate, Guid? clinicScheduleId)
    {
        if (Status != AppointmentStatus.Booked)
            throw new InvalidOperationException($"Only a booked appointment can be moved; this one is {Status}.");

        SetTime(startAt, endAt, clinicDate);
        ClinicScheduleId = clinicScheduleId;
    }

    public void CheckIn(DateTimeOffset at, int queueNumber)
    {
        if (Status != AppointmentStatus.Booked)
            throw new InvalidOperationException($"Only a booked appointment can be checked in; this one is {Status}.");

        if (queueNumber < 1)
            throw new ArgumentOutOfRangeException(nameof(queueNumber));

        Status = AppointmentStatus.CheckedIn;
        CheckedInAt = at;
        QueueNumber = queueNumber;
    }

    /// <summary>The visit was opened; the appointment is done and points at it.</summary>
    public void Complete(Guid encounterId, DateTimeOffset at)
    {
        if (Status is not (AppointmentStatus.Booked or AppointmentStatus.CheckedIn))
            throw new InvalidOperationException($"A {Status} appointment cannot be completed.");

        if (encounterId == Guid.Empty)
            throw new ArgumentException("The visit is required.", nameof(encounterId));

        Status = AppointmentStatus.Completed;
        EncounterId = encounterId;
        CompletedAt = at;
    }

    public void Cancel(Guid? reasonItemId, string reason, DateTimeOffset at)
    {
        if (Status is not (AppointmentStatus.Booked or AppointmentStatus.CheckedIn))
            throw new InvalidOperationException($"A {Status} appointment cannot be cancelled.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A cancellation reason is required.", nameof(reason));

        Status = AppointmentStatus.Cancelled;
        CancellationReasonItemId = reasonItemId;
        CancellationReason = reason.Trim();
        CancelledAt = at;
    }

    /// <summary>The slot passed without the patient; only possible once it has started.</summary>
    public void MarkNoShow(DateTimeOffset now)
    {
        if (Status != AppointmentStatus.Booked)
            throw new InvalidOperationException($"Only a booked appointment can be marked as a no-show; this one is {Status}.");

        if (now < StartAt)
            throw new InvalidOperationException("An appointment cannot be a no-show before its time.");

        Status = AppointmentStatus.NoShow;
    }

    private void SetTime(DateTimeOffset startAt, DateTimeOffset endAt, DateOnly clinicDate)
    {
        if (endAt <= startAt)
            throw new ArgumentException("An appointment must end after it starts.", nameof(endAt));

        StartAt = startAt;
        EndAt = endAt;
        ClinicDate = clinicDate;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? CleanNotes(string? notes)
    {
        var cleaned = Clean(notes);

        if (cleaned is { Length: > MaxNotesLength })
            throw new ArgumentException($"Notes are limited to {MaxNotesLength} characters.", nameof(notes));

        return cleaned;
    }
}
