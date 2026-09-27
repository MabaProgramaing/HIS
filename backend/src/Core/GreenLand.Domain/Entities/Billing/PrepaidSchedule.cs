using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A lump sum distributed across future fiscal periods via <see cref="Lines"/> (spec §119
/// Prepayments, §120 Financial Scheduling Engine) -- built minimally and inline rather than as a
/// generic scheduling engine spec §120 could otherwise be read to require, the same deliberate
/// narrowing this codebase applies to every other spec-optional abstraction. <see cref="TotalAmount"/>
/// is always the lines' own sum, derived rather than stored separately, the same "derive, don't
/// store" precedent <see cref="Budget"/>'s own Quarterly/Annual figures already follow -- there is no
/// separate total to drift out of sync with what the lines actually add up to. Recognizing a line
/// (posting that period's real Journal Entry) is <c>RecognizePrepaidScheduleLineCommand</c>'s own
/// job, not this entity's -- the same split <c>FixedAsset</c>/<c>DepreciationEntry</c> already have
/// between "the thing being scheduled" and "one posted period against it."</summary>
public sealed class PrepaidSchedule : AuditableEntity
{
    /// <summary>The group company this prepaid schedule belongs to (spec §47); null in a single-company setup. Set when it is created; every recognition posts to this company's books.</summary>
    public Guid? CompanyId { get; private set; }

    public string Number { get; private set; } = null!;

    public PrepaidScheduleType Type { get; private set; }

    public Guid PrepaidAccountId { get; private set; }

    public Guid RecognitionAccountId { get; private set; }

    public string? Description { get; private set; }

    private readonly List<PrepaidScheduleLine> _lines = [];

    public IReadOnlyCollection<PrepaidScheduleLine> Lines => _lines.AsReadOnly();

    public decimal TotalAmount => _lines.Sum(l => l.Amount);

    private PrepaidSchedule()
    {
    }

    public static PrepaidSchedule Create(
        Func<Guid, string> numberFactory,
        PrepaidScheduleType type,
        Guid prepaidAccountId,
        Guid recognitionAccountId,
        string? description)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (prepaidAccountId == Guid.Empty)
            throw new ArgumentException("Prepaid account is required.", nameof(prepaidAccountId));

        if (recognitionAccountId == Guid.Empty)
            throw new ArgumentException("Recognition account is required.", nameof(recognitionAccountId));

        var schedule = new PrepaidSchedule
        {
            Type = type,
            PrepaidAccountId = prepaidAccountId,
            RecognitionAccountId = recognitionAccountId,
            Description = description?.Trim()
        };

        var number = numberFactory(schedule.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Prepaid schedule number is required.", nameof(numberFactory));

        schedule.Number = number.Trim();

        return schedule;
    }

    public PrepaidScheduleLine AddLine(Guid fiscalPeriodId, decimal amount)
    {
        var line = PrepaidScheduleLine.Create(fiscalPeriodId, amount);
        line.AssignToSchedule(Id);
        _lines.Add(line);
        return line;
    }

    /// <summary>Recognizing means posting the real Journal Entry for one specific period -- the
    /// caller (<c>RecognizePrepaidScheduleLineCommandHandler</c>) builds and posts that entry first,
    /// then calls this to record the link, the same order <c>RunDepreciationCommandHandler</c>
    /// already follows for its own per-period ledger entries.</summary>
    public void RecognizeLine(Guid lineId, Guid journalEntryId)
    {
        var line = _lines.FirstOrDefault(l => l.Id == lineId);

        if (line is null)
            throw new ArgumentException($"Schedule line '{lineId}' was not found on this schedule.", nameof(lineId));

        line.MarkRecognized(journalEntryId);
    }

    /// <summary>Which group company the prepaid schedule belongs to, or none.</summary>
    public void AssignCompany(Guid? companyId)
    {
        if (companyId == Guid.Empty)
            throw new ArgumentException("Company cannot be an empty id.", nameof(companyId));

        CompanyId = companyId;
    }
}
