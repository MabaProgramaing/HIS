namespace GreenLand.Domain.Entities.Billing;

/// <summary>Which side of the accrual is being recognized before the real invoice arrives (spec
/// §118): an expense already incurred (a bill not yet received) or revenue already earned (an
/// invoice not yet issued).</summary>
public enum AccrualType
{
    ExpenseAccrual,
    RevenueAccrual
}
