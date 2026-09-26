using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class PrepaidScheduleTests
{
    private static PrepaidSchedule CreateSchedule(PrepaidScheduleType type = PrepaidScheduleType.PrepaidExpense) =>
        PrepaidSchedule.Create(id => $"PPD-{id:N}", type, Guid.NewGuid(), Guid.NewGuid(), "Test schedule");

    [Fact]
    public void Create_ValidSchedule_SetsAllFieldsAndStartsWithNoLines()
    {
        var prepaidAccountId = Guid.NewGuid();
        var recognitionAccountId = Guid.NewGuid();

        var schedule = PrepaidSchedule.Create(id => $"PPD-{id:N}", PrepaidScheduleType.PrepaidExpense, prepaidAccountId, recognitionAccountId, "Annual insurance");

        Assert.Equal(PrepaidScheduleType.PrepaidExpense, schedule.Type);
        Assert.Equal(prepaidAccountId, schedule.PrepaidAccountId);
        Assert.Equal(recognitionAccountId, schedule.RecognitionAccountId);
        Assert.Equal("Annual insurance", schedule.Description);
        Assert.Empty(schedule.Lines);
        Assert.Equal(0m, schedule.TotalAmount);
        Assert.StartsWith("PPD-", schedule.Number);
    }

    [Fact]
    public void Create_EmptyPrepaidAccountId_Throws() =>
        Assert.Throws<ArgumentException>(() => PrepaidSchedule.Create(id => $"PPD-{id:N}", PrepaidScheduleType.PrepaidExpense, Guid.Empty, Guid.NewGuid(), null));

    [Fact]
    public void Create_EmptyRecognitionAccountId_Throws() =>
        Assert.Throws<ArgumentException>(() => PrepaidSchedule.Create(id => $"PPD-{id:N}", PrepaidScheduleType.PrepaidExpense, Guid.NewGuid(), Guid.Empty, null));

    [Fact]
    public void AddLine_MultipleLines_TotalAmountIsTheirSum()
    {
        var schedule = CreateSchedule();
        var periodA = Guid.NewGuid();
        var periodB = Guid.NewGuid();

        schedule.AddLine(periodA, 1000m);
        schedule.AddLine(periodB, 1000m);

        Assert.Equal(2, schedule.Lines.Count);
        Assert.Equal(2000m, schedule.TotalAmount);
    }

    [Fact]
    public void AddLine_AssignsScheduleIdToLine()
    {
        var schedule = CreateSchedule();

        var line = schedule.AddLine(Guid.NewGuid(), 500m);

        Assert.Equal(schedule.Id, line.PrepaidScheduleId);
    }

    [Fact]
    public void AddLine_ZeroAmount_Throws()
    {
        var schedule = CreateSchedule();

        Assert.Throws<ArgumentOutOfRangeException>(() => schedule.AddLine(Guid.NewGuid(), 0m));
    }

    [Fact]
    public void RecognizeLine_ExistingLine_MarksItRecognized()
    {
        var schedule = CreateSchedule();
        var line = schedule.AddLine(Guid.NewGuid(), 1000m);
        var journalEntryId = Guid.NewGuid();

        schedule.RecognizeLine(line.Id, journalEntryId);

        Assert.True(line.Recognized);
        Assert.Equal(journalEntryId, line.JournalEntryId);
    }

    [Fact]
    public void RecognizeLine_UnknownLineId_Throws()
    {
        var schedule = CreateSchedule();

        Assert.Throws<ArgumentException>(() => schedule.RecognizeLine(Guid.NewGuid(), Guid.NewGuid()));
    }

    [Fact]
    public void RecognizeLine_AlreadyRecognizedLine_Throws()
    {
        var schedule = CreateSchedule();
        var line = schedule.AddLine(Guid.NewGuid(), 1000m);
        schedule.RecognizeLine(line.Id, Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => schedule.RecognizeLine(line.Id, Guid.NewGuid()));
    }
}
