using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One successor candidate for a <see cref="SuccessionPlan"/>'s critical position (spec §75).
/// <see cref="PotentialRating"/>/<see cref="RetentionRisk"/> also close spec §76's Talent Management ask
/// (High Potential Employees, Retention Risk) -- see the Phase 10 roadmap entry for why no separate
/// "TalentProfile" entity exists: every one of §76's bullet points already has a home here or in
/// <see cref="CareerDevelopmentPlan"/>/Phase 4's Competency catalog. "Performance" (spec §75's own field
/// list) is deliberately not a stored column -- it is read at query time from the candidate's latest
/// <see cref="PerformanceReview.OverallScore"/>, the same "computed in the DTO, not persisted" precedent
/// Compa-Ratio already set, so it can never silently drift from the real review record.
/// </summary>
public sealed class SuccessionCandidate : AuditableEntity
{
    public Guid PlanId { get; private set; }

    public Guid EmployeeId { get; private set; }

    public SuccessionReadinessLevel ReadinessLevel { get; private set; }

    public PotentialRating PotentialRating { get; private set; }

    public RiskLevel RetentionRisk { get; private set; }

    public string? DevelopmentNeeds { get; private set; }

    private SuccessionCandidate()
    {
    }

    public static SuccessionCandidate Create(
        Guid planId, Guid employeeId, SuccessionReadinessLevel readinessLevel,
        PotentialRating potentialRating, RiskLevel retentionRisk, string? developmentNeeds)
    {
        if (planId == Guid.Empty)
            throw new ArgumentException("Succession plan is required.", nameof(planId));

        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        return new SuccessionCandidate
        {
            PlanId = planId,
            EmployeeId = employeeId,
            ReadinessLevel = readinessLevel,
            PotentialRating = potentialRating,
            RetentionRisk = retentionRisk,
            DevelopmentNeeds = string.IsNullOrWhiteSpace(developmentNeeds) ? null : developmentNeeds.Trim()
        };
    }

    public void UpdateAssessment(SuccessionReadinessLevel readinessLevel, PotentialRating potentialRating, RiskLevel retentionRisk, string? developmentNeeds)
    {
        ReadinessLevel = readinessLevel;
        PotentialRating = potentialRating;
        RetentionRisk = retentionRisk;
        DevelopmentNeeds = string.IsNullOrWhiteSpace(developmentNeeds) ? null : developmentNeeds.Trim();
    }
}
