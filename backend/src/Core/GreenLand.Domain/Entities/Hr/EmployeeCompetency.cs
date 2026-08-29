using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>An employee's current status against one <see cref="Competency"/> (spec §31) -- the "as of now" projection that <see cref="CompetencyAssessment"/> events are folded into, mirroring how <see cref="EmploymentAssignment"/> keeps a current-state summary alongside its history ledger.
/// <see cref="AchievedLevel"/> (P1 gap-analysis finding) is the employee's current <see cref="CompetencyLevel"/> as of the last assessment -- null until the first assessment, since "achieved a level" implies at least one real assessment happened.</summary>
public sealed class EmployeeCompetency : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public Guid CompetencyId { get; private set; }

    public CompetencyAssessmentResult Status { get; private set; }

    public CompetencyLevel? AchievedLevel { get; private set; }

    public DateTimeOffset? LastAssessedAt { get; private set; }

    public DateOnly? ExpiryDate { get; private set; }

    public DateOnly? ReassessmentDate { get; private set; }

    private EmployeeCompetency()
    {
    }

    public static EmployeeCompetency Create(Guid employeeId, Guid competencyId)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (competencyId == Guid.Empty)
            throw new ArgumentException("Competency is required.", nameof(competencyId));

        return new EmployeeCompetency
        {
            EmployeeId = employeeId,
            CompetencyId = competencyId,
            Status = CompetencyAssessmentResult.NotAssessed
        };
    }

    public void ApplyAssessment(
        CompetencyAssessmentResult result, CompetencyLevel level, DateTimeOffset assessedAt, DateOnly? expiryDate, DateOnly? reassessmentDate)
    {
        Status = result;
        AchievedLevel = level;
        LastAssessedAt = assessedAt;
        ExpiryDate = expiryDate;
        ReassessmentDate = reassessmentDate;
    }
}
