namespace GreenLand.Domain.Entities.Hr;

/// <summary>A candidate's growth potential (spec §75's "Potential", also spec §76's "High Potential
/// Employees" -- <see cref="High"/> is what this build treats as a "HiPo"). Manually entered: no
/// 9-box/potential-scoring mechanism exists anywhere in this codebase to compute it from, the same honest
/// "no source to compute from, so a human enters it" scoping already applied to
/// <see cref="CompensationChangeRequest.PerformanceScore"/> in Phase 9.</summary>
public enum PotentialRating
{
    Low,
    Medium,
    High
}
