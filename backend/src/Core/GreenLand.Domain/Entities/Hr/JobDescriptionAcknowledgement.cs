using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>An employee's electronic acknowledgement of a <see cref="JobDescription"/> version (spec §29) -- signed-by/signed-at metadata, the same honest substitute for a real e-signature already used for contract signatures.</summary>
public sealed class JobDescriptionAcknowledgement : AuditableEntity
{
    public Guid JobDescriptionId { get; private set; }

    public Guid EmployeeId { get; private set; }

    public string SignedBy { get; private set; } = null!;

    public DateTimeOffset AcknowledgedAt { get; private set; }

    private JobDescriptionAcknowledgement()
    {
    }

    public static JobDescriptionAcknowledgement Create(Guid jobDescriptionId, Guid employeeId, string signedBy, DateTimeOffset acknowledgedAt)
    {
        if (jobDescriptionId == Guid.Empty)
            throw new ArgumentException("Job description is required.", nameof(jobDescriptionId));

        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (string.IsNullOrWhiteSpace(signedBy))
            throw new ArgumentException("Signed-by is required.", nameof(signedBy));

        return new JobDescriptionAcknowledgement
        {
            JobDescriptionId = jobDescriptionId,
            EmployeeId = employeeId,
            SignedBy = signedBy.Trim(),
            AcknowledgedAt = acknowledgedAt
        };
    }
}
