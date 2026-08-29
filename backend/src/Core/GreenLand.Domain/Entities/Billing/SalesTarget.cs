using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>One revenue target for one <see cref="Salesperson"/> in one fiscal period (spec §19
/// Sales Targets/Target Achievement) -- deliberately the same single-period grain
/// <c>GetSalespersonPerformanceQueryHandler</c> already uses for Revenue by Salesperson, so Target
/// Achievement can compare like-for-like against that exact same figure rather than introducing a
/// different cumulative convention just for this one metric.</summary>
public sealed class SalesTarget : AuditableEntity
{
    public Guid SalespersonId { get; private set; }

    public Guid FiscalPeriodId { get; private set; }

    public decimal TargetAmount { get; private set; }

    private SalesTarget()
    {
    }

    public static SalesTarget Create(Guid salespersonId, Guid fiscalPeriodId, decimal targetAmount)
    {
        if (salespersonId == Guid.Empty)
            throw new ArgumentException("Salesperson is required.", nameof(salespersonId));

        if (fiscalPeriodId == Guid.Empty)
            throw new ArgumentException("Fiscal period is required.", nameof(fiscalPeriodId));

        if (targetAmount <= 0)
            throw new ArgumentOutOfRangeException(nameof(targetAmount), "Target amount must be positive.");

        return new SalesTarget
        {
            SalespersonId = salespersonId,
            FiscalPeriodId = fiscalPeriodId,
            TargetAmount = targetAmount
        };
    }
}
