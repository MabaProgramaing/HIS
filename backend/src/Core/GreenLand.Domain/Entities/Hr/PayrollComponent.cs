using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>An HR-editable earning/deduction/employer-contribution definition (spec §51-53) -- ordinary
/// master-data lifecycle (soft delete + Activate/Deactivate), unlike the payroll *results* it produces
/// (<see cref="Payslip"/>/<see cref="PayslipLine"/>), which spec §128 requires business actions for
/// instead. Scope fields follow <see cref="LeavePolicy"/>/<see cref="OnboardingTemplate"/>'s "all null =
/// applies to everyone" convention, except every matching active component applies (not just the most
/// specific one) -- a payslip is built from many components at once, not a single matched policy.
/// <see cref="CalculationOrder"/> is this build's honest substitute for spec §53's "dependency ordering":
/// components run ascending by this field, so a <see cref="PayrollCalculationMethod.PercentageOfGrossEarnings"/>
/// component naturally sums whatever earning components already ran at a lower order.</summary>
public sealed class PayrollComponent : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? ArabicName { get; private set; }

    public PayrollComponentType ComponentType { get; private set; }

    public PayrollCalculationMethod CalculationMethod { get; private set; }

    public PayrollSourceEventType? SourceEventType { get; private set; }

    public decimal? RateValue { get; private set; }

    public int CalculationOrder { get; private set; }

    /// <summary>True for components with no real computed source yet (e.g. Housing Allowance, Income Tax)
    /// -- HR keys in the actual amount per payroll run rather than this engine fabricating a rate the spec
    /// never supplies (no tax-bracket or social-insurance-rate table exists anywhere in this build).</summary>
    public bool RequiresManualAmountPerRun { get; private set; }

    public Guid? FacilityId { get; private set; }

    public EmployeeType? EmployeeType { get; private set; }

    public int? MinJobGradeLevel { get; private set; }

    public bool IsActive { get; private set; }

    private PayrollComponent()
    {
    }

    public static PayrollComponent Create(
        string code,
        string name,
        string? arabicName,
        PayrollComponentType componentType,
        PayrollCalculationMethod calculationMethod,
        PayrollSourceEventType? sourceEventType,
        decimal? rateValue,
        int calculationOrder,
        bool requiresManualAmountPerRun,
        Guid? facilityId,
        EmployeeType? employeeType,
        int? minJobGradeLevel)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Payroll component code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Payroll component name is required.", nameof(name));

        if (calculationMethod == PayrollCalculationMethod.SourceEventAmount && sourceEventType is null)
            throw new ArgumentException("A source event type is required when the calculation method is SourceEventAmount.", nameof(sourceEventType));

        if (calculationMethod != PayrollCalculationMethod.SourceEventAmount && !requiresManualAmountPerRun && rateValue is null)
            throw new ArgumentException("A rate value is required unless the amount is entered manually per run.", nameof(rateValue));

        return new PayrollComponent
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim(),
            ComponentType = componentType,
            CalculationMethod = calculationMethod,
            SourceEventType = calculationMethod == PayrollCalculationMethod.SourceEventAmount ? sourceEventType : null,
            RateValue = rateValue,
            CalculationOrder = calculationOrder,
            RequiresManualAmountPerRun = requiresManualAmountPerRun,
            FacilityId = facilityId,
            EmployeeType = employeeType,
            MinJobGradeLevel = minJobGradeLevel,
            IsActive = true
        };
    }

    public void Update(
        string name,
        string? arabicName,
        PayrollCalculationMethod calculationMethod,
        PayrollSourceEventType? sourceEventType,
        decimal? rateValue,
        int calculationOrder,
        bool requiresManualAmountPerRun,
        Guid? facilityId,
        EmployeeType? employeeType,
        int? minJobGradeLevel)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Payroll component name is required.", nameof(name));

        if (calculationMethod == PayrollCalculationMethod.SourceEventAmount && sourceEventType is null)
            throw new ArgumentException("A source event type is required when the calculation method is SourceEventAmount.", nameof(sourceEventType));

        if (calculationMethod != PayrollCalculationMethod.SourceEventAmount && !requiresManualAmountPerRun && rateValue is null)
            throw new ArgumentException("A rate value is required unless the amount is entered manually per run.", nameof(rateValue));

        Name = name.Trim();
        ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim();
        CalculationMethod = calculationMethod;
        SourceEventType = calculationMethod == PayrollCalculationMethod.SourceEventAmount ? sourceEventType : null;
        RateValue = rateValue;
        CalculationOrder = calculationOrder;
        RequiresManualAmountPerRun = requiresManualAmountPerRun;
        FacilityId = facilityId;
        EmployeeType = employeeType;
        MinJobGradeLevel = minJobGradeLevel;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
