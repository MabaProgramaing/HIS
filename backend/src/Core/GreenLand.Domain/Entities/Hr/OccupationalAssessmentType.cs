namespace GreenLand.Domain.Entities.Hr;

/// <summary>Spec §82's Pre-Employment Medical Assessment / Periodic Medical Examination / Return to Work / Fitness to Work all share one shape (a scheduled assessment producing a fitness outcome) -- distinguished by this type rather than four separate entities.</summary>
public enum OccupationalAssessmentType
{
    PreEmploymentMedical,
    PeriodicExamination,
    ReturnToWork,
    FitnessForDutyReview,
    Other
}
