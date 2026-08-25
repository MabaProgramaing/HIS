namespace GreenLand.Domain.Entities.Billing;

/// <summary>Which side of a <see cref="JournalEntryLine"/> increases an <see cref="Account"/>'s balance.</summary>
public enum NormalBalance
{
    Debit = 1,
    Credit = 2
}
