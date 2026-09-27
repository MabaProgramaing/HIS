using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class RecurringJournalTemplateTests
{
    private static readonly Guid Rent = Guid.NewGuid();
    private static readonly Guid Bank = Guid.NewGuid();

    private static IReadOnlyList<RecurringJournalLineDraft> Lines(decimal amount = 1000m) =>
        [new(Rent, amount, 0m, "Rent"), new(Bank, 0m, amount)];

    private static RecurringJournalTemplate Monthly(DateOnly start, DateOnly? end = null, int? max = null) =>
        RecurringJournalTemplate.Create("RENT", "Office rent", null, Lines(), RecurrenceFrequency.Monthly, 1, start, end, max);

    [Fact]
    public void Create_Unbalanced_Throws() =>
        Assert.Throws<ArgumentException>(() => RecurringJournalTemplate.Create("X", "X", null, [new(Rent, 10m, 0m), new(Bank, 0m, 9m)]));

    [Fact]
    public void Create_WithoutSchedule_IsAPlainTemplate()
    {
        var template = RecurringJournalTemplate.Create("ACCR", "Month-end accrual", null, Lines());

        Assert.False(template.IsScheduled);
        Assert.Null(template.NextRunDate);
        Assert.False(template.IsDue(new DateOnly(2030, 1, 1)));
    }

    [Fact]
    public void Revise_ReplacesTheLines_AndKeepsTheScheduleWhereItWas()
    {
        var template = Monthly(new DateOnly(2026, 1, 1));
        template.RecordRun();

        template.Revise("Office rent (new lease)", "From February", Lines(1200m));

        Assert.Equal("Office rent (new lease)", template.Name);
        Assert.Equal(2, template.Lines.Count);
        Assert.Equal(1200m, template.Lines.Sum(l => l.Debit));
        Assert.Equal(new DateOnly(2026, 2, 1), template.NextRunDate);
    }

    [Fact]
    public void Revise_Unbalanced_Throws() =>
        Assert.Throws<ArgumentException>(() => Monthly(new DateOnly(2026, 1, 1)).Revise("X", null, [new(Rent, 10m, 0m), new(Bank, 0m, 9m)]));

    [Fact]
    public void Monthly_FromThe31st_LandsOnEachMonthEnd()
    {
        var template = Monthly(new DateOnly(2026, 1, 31));

        Assert.Equal(new DateOnly(2026, 1, 31), template.RecordRun());
        Assert.Equal(new DateOnly(2026, 2, 28), template.RecordRun());
        Assert.Equal(new DateOnly(2026, 3, 31), template.RecordRun());
        Assert.Equal(new DateOnly(2026, 4, 30), template.NextRunDate);
    }

    [Theory]
    [InlineData(RecurrenceFrequency.Daily, 1, "2026-01-02")]
    [InlineData(RecurrenceFrequency.Weekly, 2, "2026-01-15")]
    [InlineData(RecurrenceFrequency.Quarterly, 1, "2026-04-01")]
    [InlineData(RecurrenceFrequency.Yearly, 1, "2027-01-01")]
    [InlineData(RecurrenceFrequency.Custom, 10, "2026-01-11")]
    public void Advance_StepsByFrequencyAndInterval(RecurrenceFrequency frequency, int interval, string expected)
    {
        var template = RecurringJournalTemplate.Create("T", "T", null, Lines(), frequency, interval, new DateOnly(2026, 1, 1));

        template.RecordRun();

        Assert.Equal(DateOnly.Parse(expected), template.NextRunDate);
    }

    [Fact]
    public void Schedule_CompletesAtItsOccurrenceLimit()
    {
        var template = Monthly(new DateOnly(2026, 1, 1), max: 2);

        template.RecordRun();
        template.RecordRun();

        Assert.Equal(RecurringJournalStatus.Completed, template.Status);
        Assert.Null(template.NextRunDate);
        Assert.Throws<InvalidOperationException>(() => template.RecordRun());
    }

    [Fact]
    public void Schedule_CompletesPastItsEndDate()
    {
        var template = Monthly(new DateOnly(2026, 1, 15), end: new DateOnly(2026, 2, 20));

        template.RecordRun();
        template.RecordRun();

        Assert.Equal(RecurringJournalStatus.Completed, template.Status);
    }

    [Fact]
    public void Paused_IsNeverDue()
    {
        var template = Monthly(new DateOnly(2026, 1, 1));
        template.Pause();

        Assert.False(template.IsDue(new DateOnly(2026, 6, 1)));

        template.Resume();
        Assert.True(template.IsDue(new DateOnly(2026, 6, 1)));
    }
}
