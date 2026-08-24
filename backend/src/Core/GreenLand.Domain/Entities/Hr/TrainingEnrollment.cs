using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One employee's enrollment into a <see cref="TrainingSession"/> (spec §72's Attendance/Exams/
/// Assessments/Certificates). This lean LMS deliberately has no separate "Training Request" entity/
/// approval gate: spec §72 lists "Training Requests" alongside Attendance/Certificates as things the LMS
/// tracks, but -- unlike Compensation/Loans/Expense Claims -- never calls out an approval workflow for it,
/// so an enrollment starting at <see cref="TrainingEnrollmentStatus.Enrolled"/> already doubles as the
/// request. <see cref="Score"/>/<see cref="CertificateReference"/> stand in for a full exam/assessment
/// rubric and a real certificate-issuance system, neither of which exists elsewhere in this codebase to
/// honestly integrate with.
/// </summary>
public sealed class TrainingEnrollment : AuditableEntity
{
    public Guid SessionId { get; private set; }

    public Guid EmployeeId { get; private set; }

    public TrainingEnrollmentStatus Status { get; private set; }

    public DateTimeOffset EnrolledAt { get; private set; }

    public DateOnly? CompletionDate { get; private set; }

    public decimal? Score { get; private set; }

    public string? CertificateReference { get; private set; }

    public string? Notes { get; private set; }

    private TrainingEnrollment()
    {
    }

    public static TrainingEnrollment Create(Guid sessionId, Guid employeeId, DateTimeOffset enrolledAt)
    {
        if (sessionId == Guid.Empty)
            throw new ArgumentException("Session is required.", nameof(sessionId));

        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        return new TrainingEnrollment
        {
            SessionId = sessionId,
            EmployeeId = employeeId,
            Status = TrainingEnrollmentStatus.Enrolled,
            EnrolledAt = enrolledAt
        };
    }

    public void MarkCompleted(DateOnly completionDate, decimal? score, string? certificateReference)
    {
        if (Status != TrainingEnrollmentStatus.Enrolled)
            throw new InvalidOperationException("Only an enrolled record can be marked completed.");

        if (score is < 0 or > 100)
            throw new ArgumentException("Score must be between 0 and 100.", nameof(score));

        Status = TrainingEnrollmentStatus.Completed;
        CompletionDate = completionDate;
        Score = score;
        CertificateReference = string.IsNullOrWhiteSpace(certificateReference) ? null : certificateReference.Trim();
    }

    public void MarkFailed(DateOnly completionDate, decimal? score, string? notes)
    {
        if (Status != TrainingEnrollmentStatus.Enrolled)
            throw new InvalidOperationException("Only an enrolled record can be marked failed.");

        if (score is < 0 or > 100)
            throw new ArgumentException("Score must be between 0 and 100.", nameof(score));

        Status = TrainingEnrollmentStatus.Failed;
        CompletionDate = completionDate;
        Score = score;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public void MarkNoShow()
    {
        if (Status != TrainingEnrollmentStatus.Enrolled)
            throw new InvalidOperationException("Only an enrolled record can be marked no-show.");

        Status = TrainingEnrollmentStatus.NoShow;
    }

    public void Cancel()
    {
        if (Status != TrainingEnrollmentStatus.Enrolled)
            throw new InvalidOperationException("Only an enrolled record can be cancelled.");

        Status = TrainingEnrollmentStatus.Cancelled;
    }
}
