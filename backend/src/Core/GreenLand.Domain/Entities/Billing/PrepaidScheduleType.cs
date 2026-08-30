namespace GreenLand.Domain.Entities.Billing;

/// <summary>Which spec §119 scope a <see cref="PrepaidSchedule"/> distributes over its
/// <see cref="PrepaidScheduleLine"/>s: a lump-sum payment made now that becomes Expense over future
/// periods (a prepaid asset unwinding), or a lump sum received now that becomes Revenue over future
/// periods (a deferred-revenue liability unwinding).</summary>
public enum PrepaidScheduleType
{
    PrepaidExpense,
    DeferredRevenue
}
