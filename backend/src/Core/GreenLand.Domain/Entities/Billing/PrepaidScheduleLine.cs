using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>One period's planned recognition amount within a <see cref="PrepaidSchedule"/> (spec
/// §119-120's own "Total Prepayment: $12,000 / 12 Months / $1,000/Month" Schedule Line example).
/// <see cref="Recognized"/>/<see cref="JournalEntryId"/> only get set once <c>RecognizePrepaidScheduleLine</c>
/// actually posts this specific period's Journal Entry -- an unrecognized line has posted nothing yet.</summary>
public sealed class PrepaidScheduleLine : AuditableEntity
{
    public Guid PrepaidScheduleId { get; private set; }

    public Guid FiscalPeriodId { get; private set; }

    public decimal Amount { get; private set; }

    public bool Recognized { get; private set; }

    public Guid? JournalEntryId { get; private set; }

    private PrepaidScheduleLine()
    {
    }

    internal static PrepaidScheduleLine Create(Guid fiscalPeriodId, decimal amount)
    {
        if (fiscalPeriodId == Guid.Empty)
            throw new ArgumentException("Fiscal period is required.", nameof(fiscalPeriodId));

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Schedule line amount must be positive.");

        return new PrepaidScheduleLine
        {
            FiscalPeriodId = fiscalPeriodId,
            Amount = amount
        };
    }

    internal void AssignToSchedule(Guid prepaidScheduleId) => PrepaidScheduleId = prepaidScheduleId;

    internal void MarkRecognized(Guid journalEntryId)
    {
        if (Recognized)
            throw new InvalidOperationException("This schedule line has already been recognized.");

        if (journalEntryId == Guid.Empty)
            throw new ArgumentException("Journal entry is required.", nameof(journalEntryId));

        Recognized = true;
        JournalEntryId = journalEntryId;
    }
}
