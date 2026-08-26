using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class CommitteeMeetingTests
{
    [Theory]
    [InlineData(0, 3, false)]
    [InlineData(2, 3, false)]
    [InlineData(3, 3, true)]
    [InlineData(5, 3, true)]
    public void IsQuorumMet_ComparesRealAttendeeCountAgainstQuorumRequired(int attendeeCount, int quorumRequired, bool expected)
    {
        var meeting = CommitteeMeeting.Create(Guid.NewGuid(), DateTimeOffset.UtcNow, quorumRequired);

        Assert.Equal(expected, meeting.IsQuorumMet(attendeeCount));
    }

    [Fact]
    public void MarkHeld_WhenScheduled_TransitionsToHeld()
    {
        var meeting = CommitteeMeeting.Create(Guid.NewGuid(), DateTimeOffset.UtcNow, 3);

        meeting.MarkHeld();

        Assert.Equal(CommitteeMeetingStatus.Held, meeting.Status);
    }

    [Fact]
    public void MarkHeld_WhenAlreadyHeld_Throws()
    {
        var meeting = CommitteeMeeting.Create(Guid.NewGuid(), DateTimeOffset.UtcNow, 3);
        meeting.MarkHeld();

        Assert.Throws<InvalidOperationException>(() => meeting.MarkHeld());
    }

    [Fact]
    public void Cancel_WhenAlreadyHeld_Throws()
    {
        var meeting = CommitteeMeeting.Create(Guid.NewGuid(), DateTimeOffset.UtcNow, 3);
        meeting.MarkHeld();

        Assert.Throws<InvalidOperationException>(() => meeting.Cancel());
    }
}
