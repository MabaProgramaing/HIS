using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>How often a recurring journal repeats (spec §82, §177). <see cref="Custom"/> is every
/// <see cref="RecurringJournalTemplate.IntervalCount"/> days.</summary>
public enum RecurrenceFrequency
{
    Daily = 1,
    Weekly = 2,
    Monthly = 3,
    Quarterly = 4,
    Yearly = 5,
    Custom = 6,
}

public enum RecurringJournalStatus
{
    Active = 1,
    Paused = 2,

    /// <summary>Past its end date or occurrence count; nothing more will be generated.</summary>
    Completed = 3,
}

/// <summary>
/// A journal template (spec §176) that may also repeat on a schedule (spec §82, §177): rent, subscriptions,
/// insurance and the like. Without a <see cref="Frequency"/> it is only a template, used by hand. With one, the
/// daily job generates an entry for every occurrence that has fallen due, recording each in a
/// <see cref="RecurringJournalRun"/> whose (template, occurrence date) is unique -- so a retried or overlapping run
/// can never post the same occurrence twice (spec §164).
///
/// <para>Generated entries are Draft for the normal maker-checker review unless <see cref="AutoPost"/> is set, in
/// which case they are posted as system entries -- a decision taken once, when the template is approved for that.</para>
/// </summary>
public sealed class RecurringJournalTemplate : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? Description { get; private set; }

    public RecurrenceFrequency? Frequency { get; private set; }

    /// <summary>Repeat every N frequency units (every 2 months, every 10 days for Custom). At least 1.</summary>
    public int IntervalCount { get; private set; } = 1;

    public DateOnly? StartDate { get; private set; }

    public DateOnly? EndDate { get; private set; }

    /// <summary>Stop after this many generated entries; null for no limit.</summary>
    public int? MaxOccurrences { get; private set; }

    public int OccurrencesGenerated { get; private set; }

    /// <summary>The next occurrence to generate; null for a plain template or one that has completed.</summary>
    public DateOnly? NextRunDate { get; private set; }

    public DateOnly? LastRunDate { get; private set; }

    public bool AutoPost { get; private set; }

    public RecurringJournalStatus Status { get; private set; }

    private readonly List<RecurringJournalTemplateLine> _lines = [];

    public IReadOnlyCollection<RecurringJournalTemplateLine> Lines => _lines.AsReadOnly();

    public bool IsScheduled => Frequency is not null;

    private RecurringJournalTemplate()
    {
    }

    public static RecurringJournalTemplate Create(
        string code, string name, string? description, IReadOnlyList<RecurringJournalLineDraft> lines,
        RecurrenceFrequency? frequency = null, int intervalCount = 1, DateOnly? startDate = null, DateOnly? endDate = null,
        int? maxOccurrences = null, bool autoPost = false)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Template code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Template name is required.", nameof(name));

        ArgumentNullException.ThrowIfNull(lines);

        if (lines.Count < 2)
            throw new ArgumentException("A journal template needs at least two lines.", nameof(lines));

        if (lines.Sum(l => l.Debit) != lines.Sum(l => l.Credit))
            throw new ArgumentException("A journal template must balance: total debits must equal total credits.", nameof(lines));

        var template = new RecurringJournalTemplate
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            Status = RecurringJournalStatus.Active,
        };

        for (var i = 0; i < lines.Count; i++)
            template._lines.Add(RecurringJournalTemplateLine.Create(template.Id, i + 1, lines[i]));

        template.SetSchedule(frequency, intervalCount, startDate, endDate, maxOccurrences, autoPost);

        return template;
    }

    /// <summary>Rewrites the template's name and lines (spec §176: templates are maintained, not re-keyed). Entries already
    /// generated keep the lines they were made with; only later occurrences use the new ones.</summary>
    public void Revise(string name, string? description, IReadOnlyList<RecurringJournalLineDraft> lines)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Template name is required.", nameof(name));

        ArgumentNullException.ThrowIfNull(lines);

        if (lines.Count < 2)
            throw new ArgumentException("A journal template needs at least two lines.", nameof(lines));

        if (lines.Sum(l => l.Debit) != lines.Sum(l => l.Credit))
            throw new ArgumentException("A journal template must balance: total debits must equal total credits.", nameof(lines));

        var replacement = lines.Select((l, i) => RecurringJournalTemplateLine.Create(Id, i + 1, l)).ToList();

        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();

        // Line n keeps its row and takes the new figures, so (template, line number) never briefly exists twice.
        _lines.Sort((a, b) => a.LineNumber.CompareTo(b.LineNumber));

        for (var i = 0; i < replacement.Count; i++)
        {
            if (i < _lines.Count)
                _lines[i].CopyFrom(replacement[i]);
            else
                _lines.Add(replacement[i]);
        }

        if (_lines.Count > replacement.Count)
            _lines.RemoveRange(replacement.Count, _lines.Count - replacement.Count);
    }

    /// <summary>Replaces the schedule. The next occurrence restarts from <paramref name="startDate"/> but never
    /// goes back over one already generated.</summary>
    public void SetSchedule(RecurrenceFrequency? frequency, int intervalCount, DateOnly? startDate, DateOnly? endDate, int? maxOccurrences, bool autoPost)
    {
        if (frequency is { } f && !Enum.IsDefined(f))
            throw new ArgumentException("Frequency must be a recognized value.", nameof(frequency));

        if (intervalCount < 1)
            throw new ArgumentOutOfRangeException(nameof(intervalCount), "The interval must be at least 1.");

        if (frequency is not null && startDate is null)
            throw new ArgumentException("A recurring journal needs a start date.", nameof(startDate));

        if (endDate < startDate)
            throw new ArgumentException("The end date cannot be before the start date.", nameof(endDate));

        if (maxOccurrences is < 1)
            throw new ArgumentOutOfRangeException(nameof(maxOccurrences), "The occurrence limit must be at least 1.");

        Frequency = frequency;
        IntervalCount = intervalCount;
        StartDate = frequency is null ? null : startDate;
        EndDate = frequency is null ? null : endDate;
        MaxOccurrences = frequency is null ? null : maxOccurrences;
        AutoPost = autoPost;

        var next = StartDate;
        while (next is { } d && LastRunDate is { } last && d <= last)
            next = Advance(d);

        NextRunDate = next;

        if (Status == RecurringJournalStatus.Completed)
            Status = RecurringJournalStatus.Active;

        CompleteIfExhausted();
    }

    public void Pause()
    {
        if (Status != RecurringJournalStatus.Active)
            throw new InvalidOperationException($"Cannot pause a {Status} recurring journal.");

        Status = RecurringJournalStatus.Paused;
    }

    public void Resume()
    {
        if (Status != RecurringJournalStatus.Paused)
            throw new InvalidOperationException($"Cannot resume a {Status} recurring journal.");

        Status = RecurringJournalStatus.Active;
        CompleteIfExhausted();
    }

    /// <summary>Whether an occurrence is due on or before <paramref name="asOf"/>.</summary>
    public bool IsDue(DateOnly asOf) => Status == RecurringJournalStatus.Active && NextRunDate is { } next && next <= asOf;

    /// <summary>Records that the occurrence on <see cref="NextRunDate"/> was generated and moves to the next one.</summary>
    public DateOnly RecordRun()
    {
        if (NextRunDate is not { } occurrence || Status != RecurringJournalStatus.Active)
            throw new InvalidOperationException("This recurring journal has no occurrence due.");

        LastRunDate = occurrence;
        OccurrencesGenerated++;
        NextRunDate = Advance(occurrence);
        CompleteIfExhausted();

        return occurrence;
    }

    /// <summary>The occurrence after <paramref name="date"/>. Month-based steps count from the start date so a
    /// schedule starting on the 31st lands on each month's last day instead of drifting to the 28th.</summary>
    public DateOnly Advance(DateOnly date) =>
        RecurrenceCalendar.Next(Frequency ?? throw new InvalidOperationException("A plain template has no schedule."), IntervalCount, StartDate!.Value, date);

    private void CompleteIfExhausted()
    {
        if (Frequency is null)
            return;

        if ((EndDate is { } end && NextRunDate > end) || (MaxOccurrences is { } max && OccurrencesGenerated >= max))
        {
            Status = RecurringJournalStatus.Completed;
            NextRunDate = null;
        }
    }
}

/// <summary>One line of a template, as keyed: account, amount and the dimensions the generated line carries.</summary>
public sealed record RecurringJournalLineDraft(
    Guid AccountId,
    decimal Debit,
    decimal Credit,
    string? Description = null,
    Guid? CostCenterId = null,
    Guid? DepartmentId = null,
    Guid? ProjectId = null,
    Guid? BranchId = null,
    Guid? CompanyId = null);

public sealed class RecurringJournalTemplateLine : AuditableEntity
{
    public Guid TemplateId { get; private set; }

    public int LineNumber { get; private set; }

    public Guid AccountId { get; private set; }

    public decimal Debit { get; private set; }

    public decimal Credit { get; private set; }

    public string? Description { get; private set; }

    public Guid? CostCenterId { get; private set; }

    public Guid? DepartmentId { get; private set; }

    public Guid? ProjectId { get; private set; }

    public Guid? BranchId { get; private set; }

    public Guid? CompanyId { get; private set; }

    private RecurringJournalTemplateLine()
    {
    }

    internal void CopyFrom(RecurringJournalTemplateLine other)
    {
        AccountId = other.AccountId;
        Debit = other.Debit;
        Credit = other.Credit;
        Description = other.Description;
        CostCenterId = other.CostCenterId;
        DepartmentId = other.DepartmentId;
        ProjectId = other.ProjectId;
        BranchId = other.BranchId;
        CompanyId = other.CompanyId;
    }

    internal static RecurringJournalTemplateLine Create(Guid templateId, int lineNumber, RecurringJournalLineDraft draft)
    {
        if (draft.AccountId == Guid.Empty)
            throw new ArgumentException($"Line {lineNumber} needs an account.", nameof(draft));

        if (draft.Debit < 0 || draft.Credit < 0)
            throw new ArgumentOutOfRangeException(nameof(draft), $"Line {lineNumber}'s amounts cannot be negative.");

        if ((draft.Debit > 0) == (draft.Credit > 0))
            throw new ArgumentException($"Line {lineNumber} must be either a debit or a credit.", nameof(draft));

        return new RecurringJournalTemplateLine
        {
            TemplateId = templateId,
            LineNumber = lineNumber,
            AccountId = draft.AccountId,
            Debit = draft.Debit,
            Credit = draft.Credit,
            Description = string.IsNullOrWhiteSpace(draft.Description) ? null : draft.Description.Trim(),
            CostCenterId = draft.CostCenterId,
            DepartmentId = draft.DepartmentId,
            ProjectId = draft.ProjectId,
            BranchId = draft.BranchId,
            CompanyId = draft.CompanyId,
        };
    }
}

/// <summary>
/// One generated occurrence of a recurring journal. Its (template, occurrence date) pair is unique in the
/// database, which is what makes generation idempotent (spec §164): a second attempt at the same occurrence
/// fails to save instead of producing a second entry.
/// </summary>
public sealed class RecurringJournalRun : AuditableEntity
{
    public Guid TemplateId { get; private set; }

    public DateOnly OccurrenceDate { get; private set; }

    public Guid JournalEntryId { get; private set; }

    public DateTimeOffset GeneratedAt { get; private set; }

    private RecurringJournalRun()
    {
    }

    public static RecurringJournalRun Create(Guid templateId, DateOnly occurrenceDate, Guid journalEntryId, DateTimeOffset generatedAt)
    {
        if (templateId == Guid.Empty)
            throw new ArgumentException("Template is required.", nameof(templateId));

        if (journalEntryId == Guid.Empty)
            throw new ArgumentException("Journal entry is required.", nameof(journalEntryId));

        return new RecurringJournalRun
        {
            TemplateId = templateId,
            OccurrenceDate = occurrenceDate,
            JournalEntryId = journalEntryId,
            GeneratedAt = generatedAt,
        };
    }
}

/// <summary>Occurrence arithmetic shared by recurring journals and recurring invoices. Month-based steps count from the
/// start date so a schedule starting on the 31st lands on each month's last day instead of drifting to the 28th.</summary>
public static class RecurrenceCalendar
{
    public static DateOnly Next(RecurrenceFrequency frequency, int intervalCount, DateOnly start, DateOnly date)
    {
        var step = frequency;

        switch (step)
        {
            case RecurrenceFrequency.Daily:
                return date.AddDays(intervalCount);
            case RecurrenceFrequency.Custom:
                return date.AddDays(intervalCount);
            case RecurrenceFrequency.Weekly:
                return date.AddDays(7 * intervalCount);
        }

        var monthsPerStep = step switch
        {
            RecurrenceFrequency.Monthly => 1,
            RecurrenceFrequency.Quarterly => 3,
            _ => 12,
        } * intervalCount;

        var elapsed = (date.Year - start.Year) * 12 + date.Month - start.Month;
        return start.AddMonths(elapsed + monthsPerStep);
    }
}
