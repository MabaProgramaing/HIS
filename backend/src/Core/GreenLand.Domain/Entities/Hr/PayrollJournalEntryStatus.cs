namespace GreenLand.Domain.Entities.Hr;

/// <summary>Whether a <see cref="PayrollJournalEntry"/> has actually been keyed into the real external GL
/// yet (spec §48 financial-controls gap-analysis finding) -- this build has no GL/accounting system to post
/// into, so "posting" a journal entry here only ever produces a correct, queryable/exportable record; this
/// status is the one real signal of whether someone has actually taken it and entered it externally.</summary>
public enum PayrollJournalEntryStatus
{
    Draft = 0,
    Exported = 1
}
