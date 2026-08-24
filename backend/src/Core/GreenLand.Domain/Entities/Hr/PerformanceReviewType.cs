namespace GreenLand.Domain.Entities.Hr;

/// <summary>The review types spec §65 lists. <see cref="Clinical"/> here is a routine performance review
/// scored against this module's fixed Goals/Competencies/Behavior/Attendance framework -- distinct from
/// the credentialing-focused <see cref="OppeEvaluation"/>/<see cref="FppeEvaluation"/> (spec §26-27),
/// which already cover ongoing/focused clinical practice evaluation and are not duplicated here.</summary>
public enum PerformanceReviewType
{
    Probation,
    Monthly,
    Quarterly,
    MidYear,
    Annual,
    Clinical,
    ThreeSixtyFeedback,
    Project
}
