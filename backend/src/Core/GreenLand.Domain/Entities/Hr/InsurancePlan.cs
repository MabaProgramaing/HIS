using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>A specific policy catalog entry offered by an <see cref="InsuranceProvider"/> (spec §62).
/// Default contribution split is a starting point; a real <see cref="InsuranceEnrollment"/> can override
/// it, matching <see cref="BenefitPlan"/>'s cost-override precedent.</summary>
public sealed class InsurancePlan : AuditableEntity
{
    public Guid InsuranceProviderId { get; private set; }

    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public InsuranceCoverageType CoverageType { get; private set; }

    public decimal DefaultEmployeeContribution { get; private set; }

    public decimal DefaultEmployerContribution { get; private set; }

    public string? CoverageDetails { get; private set; }

    public bool IsActive { get; private set; }

    private InsurancePlan()
    {
    }

    public static InsurancePlan Create(
        Guid insuranceProviderId, string code, string name, InsuranceCoverageType coverageType,
        decimal defaultEmployeeContribution, decimal defaultEmployerContribution, string? coverageDetails)
    {
        if (insuranceProviderId == Guid.Empty)
            throw new ArgumentException("Insurance provider is required.", nameof(insuranceProviderId));

        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Plan code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Plan name is required.", nameof(name));

        if (defaultEmployeeContribution < 0 || defaultEmployerContribution < 0)
            throw new ArgumentException("Contribution amounts cannot be negative.", nameof(defaultEmployeeContribution));

        return new InsurancePlan
        {
            InsuranceProviderId = insuranceProviderId,
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            CoverageType = coverageType,
            DefaultEmployeeContribution = defaultEmployeeContribution,
            DefaultEmployerContribution = defaultEmployerContribution,
            CoverageDetails = string.IsNullOrWhiteSpace(coverageDetails) ? null : coverageDetails.Trim(),
            IsActive = true
        };
    }

    public void Update(string name, decimal defaultEmployeeContribution, decimal defaultEmployerContribution, string? coverageDetails)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Plan name is required.", nameof(name));

        if (defaultEmployeeContribution < 0 || defaultEmployerContribution < 0)
            throw new ArgumentException("Contribution amounts cannot be negative.", nameof(defaultEmployeeContribution));

        Name = name.Trim();
        DefaultEmployeeContribution = defaultEmployeeContribution;
        DefaultEmployerContribution = defaultEmployerContribution;
        CoverageDetails = string.IsNullOrWhiteSpace(coverageDetails) ? null : coverageDetails.Trim();
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
