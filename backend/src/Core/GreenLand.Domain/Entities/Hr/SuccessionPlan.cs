using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// Flags one <see cref="Position"/> as critical and tracks its succession coverage (spec §75) -- a
/// dedicated linking entity rather than a boolean flag directly on <see cref="Position"/>, so the richer
/// per-position succession fields (risk, candidates) don't leak onto the base position record every other
/// module reads. <see cref="CurrentHolderEmployeeId"/> is a point-in-time snapshot taken at creation/update
/// time, not a live join to <see cref="Position"/>'s current occupant -- refreshed explicitly via
/// <see cref="UpdateCurrentHolder"/> whenever HR revisits the plan, the same deliberate "not automatically
/// re-derived" choice already made for <see cref="CompensationChangeRequest.CurrentSalary"/>.
/// </summary>
public sealed class SuccessionPlan : AuditableEntity
{
    public Guid PositionId { get; private set; }

    public Guid? CurrentHolderEmployeeId { get; private set; }

    public RiskLevel RiskOfVacancy { get; private set; }

    public string? Notes { get; private set; }

    public bool IsActive { get; private set; }

    private SuccessionPlan()
    {
    }

    public static SuccessionPlan Create(Guid positionId, Guid? currentHolderEmployeeId, RiskLevel riskOfVacancy, string? notes)
    {
        if (positionId == Guid.Empty)
            throw new ArgumentException("Position is required.", nameof(positionId));

        return new SuccessionPlan
        {
            PositionId = positionId,
            CurrentHolderEmployeeId = currentHolderEmployeeId,
            RiskOfVacancy = riskOfVacancy,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            IsActive = true
        };
    }

    public void UpdateCurrentHolder(Guid? currentHolderEmployeeId) => CurrentHolderEmployeeId = currentHolderEmployeeId;

    public void UpdateRisk(RiskLevel riskOfVacancy, string? notes)
    {
        RiskOfVacancy = riskOfVacancy;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
