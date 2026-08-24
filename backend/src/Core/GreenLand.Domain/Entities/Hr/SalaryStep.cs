using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One ordered step within a <see cref="SalaryBand"/> (spec §59) -- a fixed amount, not a computed
/// progression formula, matching this build's "no generic rule engine" convention. Annual
/// increments/progression (spec §59) advance an employee to the next step number; see
/// <c>AdvanceSalaryStepCommand</c>, which creates a new <see cref="EmploymentContract"/> revision carrying
/// the new step's <see cref="Amount"/> as the contract's <see cref="EmploymentContract.BaseSalary"/> --
/// reusing Phase 2's version/supersede pattern rather than mutating pay in place.
/// </summary>
public sealed class SalaryStep : AuditableEntity
{
    public Guid SalaryBandId { get; private set; }

    public int StepNumber { get; private set; }

    public decimal Amount { get; private set; }

    public bool IsActive { get; private set; }

    private SalaryStep()
    {
    }

    public static SalaryStep Create(Guid salaryBandId, int stepNumber, decimal amount)
    {
        if (salaryBandId == Guid.Empty)
            throw new ArgumentException("Salary band is required.", nameof(salaryBandId));

        if (stepNumber <= 0)
            throw new ArgumentException("Step number must be greater than zero.", nameof(stepNumber));

        if (amount < 0)
            throw new ArgumentException("Amount cannot be negative.", nameof(amount));

        return new SalaryStep
        {
            SalaryBandId = salaryBandId,
            StepNumber = stepNumber,
            Amount = amount,
            IsActive = true
        };
    }

    public void UpdateAmount(decimal amount)
    {
        if (amount < 0)
            throw new ArgumentException("Amount cannot be negative.", nameof(amount));

        Amount = amount;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
