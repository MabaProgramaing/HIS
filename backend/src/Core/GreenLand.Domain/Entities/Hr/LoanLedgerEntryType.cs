namespace GreenLand.Domain.Entities.Hr;

public enum LoanLedgerEntryType
{
    Disbursed = 1,
    Repayment = 2,

    /// <summary>Credits a previously-posted <see cref="Repayment"/> back onto the balance -- posted when the
    /// payroll run that carried that repayment is reversed (spec §48). Appended, not inserted, per this
    /// build's append-only-enum convention.</summary>
    Reversal = 3
}
