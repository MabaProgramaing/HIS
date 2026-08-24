using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// An HR-editable benefit catalog entry (spec §61) -- ordinary master-data lifecycle, matching
/// <see cref="PayrollComponent"/>. Employer/Employee cost are the plan's default monthly figures; a
/// specific enrollment can carry its own values when a plan varies per employee (e.g. tiered housing).
/// </summary>
public sealed class BenefitPlan : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public BenefitPlanType PlanType { get; private set; }

    public decimal EmployerCost { get; private set; }

    public decimal EmployeeCost { get; private set; }

    public string? Description { get; private set; }

    public bool AllowsDependents { get; private set; }

    public bool IsActive { get; private set; }

    private BenefitPlan()
    {
    }

    public static BenefitPlan Create(string code, string name, BenefitPlanType planType, decimal employerCost, decimal employeeCost, string? description, bool allowsDependents)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Benefit plan code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Benefit plan name is required.", nameof(name));

        if (employerCost < 0 || employeeCost < 0)
            throw new ArgumentException("Cost amounts cannot be negative.", nameof(employerCost));

        return new BenefitPlan
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            PlanType = planType,
            EmployerCost = employerCost,
            EmployeeCost = employeeCost,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            AllowsDependents = allowsDependents,
            IsActive = true
        };
    }

    public void Update(string name, decimal employerCost, decimal employeeCost, string? description, bool allowsDependents)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Benefit plan name is required.", nameof(name));

        if (employerCost < 0 || employeeCost < 0)
            throw new ArgumentException("Cost amounts cannot be negative.", nameof(employerCost));

        Name = name.Trim();
        EmployerCost = employerCost;
        EmployeeCost = employeeCost;
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        AllowsDependents = allowsDependents;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
