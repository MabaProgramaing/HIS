using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

public sealed class CandidateEducation : AuditableEntity
{
    public Guid CandidateId { get; private set; }

    public string Institution { get; private set; } = null!;

    public string Degree { get; private set; } = null!;

    public string? FieldOfStudy { get; private set; }

    public int? StartYear { get; private set; }

    public int? EndYear { get; private set; }

    public string? GradeOrGpa { get; private set; }

    private CandidateEducation()
    {
    }

    public static CandidateEducation Create(
        Guid candidateId, string institution, string degree, string? fieldOfStudy, int? startYear, int? endYear, string? gradeOrGpa)
    {
        if (candidateId == Guid.Empty)
            throw new ArgumentException("Candidate is required.", nameof(candidateId));

        if (string.IsNullOrWhiteSpace(institution))
            throw new ArgumentException("Institution is required.", nameof(institution));

        if (string.IsNullOrWhiteSpace(degree))
            throw new ArgumentException("Degree is required.", nameof(degree));

        if (startYear is not null && endYear is not null && endYear < startYear)
            throw new ArgumentException("End year cannot be before the start year.", nameof(endYear));

        return new CandidateEducation
        {
            CandidateId = candidateId,
            Institution = institution.Trim(),
            Degree = degree.Trim(),
            FieldOfStudy = string.IsNullOrWhiteSpace(fieldOfStudy) ? null : fieldOfStudy.Trim(),
            StartYear = startYear,
            EndYear = endYear,
            GradeOrGpa = string.IsNullOrWhiteSpace(gradeOrGpa) ? null : gradeOrGpa.Trim()
        };
    }
}
