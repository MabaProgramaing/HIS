namespace GreenLand.Application.Common.Messaging;

/// <summary>
/// Opts a command into Budget Control (spec §54): <c>BudgetControlBehavior</c> blocks it when
/// posting the referenced Journal Entry would push any budgeted account/cost-center combination
/// past its budgeted-to-date amount for the fiscal year. A request that doesn't implement this
/// interface passes through unchecked.
/// </summary>
public interface IBudgetControlledCommand
{
    Guid JournalEntryId { get; }
}
