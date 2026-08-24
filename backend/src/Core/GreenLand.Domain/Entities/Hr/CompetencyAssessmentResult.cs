namespace GreenLand.Domain.Entities.Hr;

/// <summary>Used both by <see cref="CompetencyAssessment.Result"/> and <see cref="EmployeeCompetency.Status"/> (spec §31).</summary>
public enum CompetencyAssessmentResult
{
    NotAssessed = 1,
    InTraining = 2,
    Competent = 3,
    NeedsImprovement = 4,
    Failed = 5,
    Expired = 6
}
