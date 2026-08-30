using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One assessment event for an employee against a <see cref="Competency"/> (spec §31) -- append-only; each new assessment is folded into the employee's <see cref="EmployeeCompetency"/> current-state row.</summary>
public sealed class CompetencyAssessment : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public Guid CompetencyId { get; private set; }

    public Guid AssessorId { get; private set; }

    public DateOnly AssessmentDate { get; private set; }

    public string? AssessmentMethod { get; private set; }

    public decimal? Score { get; private set; }

    public CompetencyAssessmentResult Result { get; private set; }

    public CompetencyLevel Level { get; private set; }

    public string? Evidence { get; private set; }

    public DateOnly? ExpiryDate { get; private set; }

    public DateOnly? ReassessmentDate { get; private set; }

    private CompetencyAssessment()
    {
    }

    public static CompetencyAssessment Create(
        Guid employeeId, Guid competencyId, Guid assessorId, DateOnly assessmentDate, string? assessmentMethod,
        decimal? score, CompetencyAssessmentResult result, CompetencyLevel level, string? evidence, DateOnly? expiryDate,
        DateOnly? reassessmentDate)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (competencyId == Guid.Empty)
            throw new ArgumentException("Competency is required.", nameof(competencyId));

        if (assessorId == Guid.Empty)
            throw new ArgumentException("Assessor is required.", nameof(assessorId));

        return new CompetencyAssessment
        {
            EmployeeId = employeeId,
            CompetencyId = competencyId,
            AssessorId = assessorId,
            AssessmentDate = assessmentDate,
            AssessmentMethod = string.IsNullOrWhiteSpace(assessmentMethod) ? null : assessmentMethod.Trim(),
            Score = score,
            Result = result,
            Level = level,
            Evidence = string.IsNullOrWhiteSpace(evidence) ? null : evidence.Trim(),
            ExpiryDate = expiryDate,
            ReassessmentDate = reassessmentDate
        };
    }
}
