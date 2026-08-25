using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One employee's career aspiration and target role (spec §74). Kept deliberately lightweight: the spec's
/// own gap-analysis ask ("Employee Current Profile vs. Target Position Requirements") is answered as a
/// real, callable query (<c>GetCareerDevelopmentGapAnalysisQuery</c>) comparing the employee's
/// <see cref="EmployeeCompetency"/> rows against <see cref="TargetPositionId"/>'s <see cref="PositionCompetency"/>
/// requirements -- reusing Phase 4's competency machinery rather than duplicating it -- so this entity
/// itself only needs to record the aspiration and its development actions.
/// </summary>
public sealed class CareerDevelopmentPlan : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public string CareerGoal { get; private set; } = null!;

    public Guid? TargetPositionId { get; private set; }

    public CareerDevelopmentPlanStatus Status { get; private set; }

    public string? Notes { get; private set; }

    private CareerDevelopmentPlan()
    {
    }

    public static CareerDevelopmentPlan Create(Guid employeeId, string careerGoal, Guid? targetPositionId, string? notes)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (string.IsNullOrWhiteSpace(careerGoal))
            throw new ArgumentException("Career goal is required.", nameof(careerGoal));

        return new CareerDevelopmentPlan
        {
            EmployeeId = employeeId,
            CareerGoal = careerGoal.Trim(),
            TargetPositionId = targetPositionId,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            Status = CareerDevelopmentPlanStatus.Active
        };
    }

    public void Update(string careerGoal, Guid? targetPositionId, string? notes)
    {
        if (Status != CareerDevelopmentPlanStatus.Active)
            throw new InvalidOperationException("Only an active plan can be edited.");

        if (string.IsNullOrWhiteSpace(careerGoal))
            throw new ArgumentException("Career goal is required.", nameof(careerGoal));

        CareerGoal = careerGoal.Trim();
        TargetPositionId = targetPositionId;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public void MarkAchieved()
    {
        if (Status != CareerDevelopmentPlanStatus.Active)
            throw new InvalidOperationException("Only an active plan can be marked achieved.");

        Status = CareerDevelopmentPlanStatus.Achieved;
    }

    public void Cancel()
    {
        if (Status != CareerDevelopmentPlanStatus.Active)
            throw new InvalidOperationException("Only an active plan can be cancelled.");

        Status = CareerDevelopmentPlanStatus.Cancelled;
    }
}
