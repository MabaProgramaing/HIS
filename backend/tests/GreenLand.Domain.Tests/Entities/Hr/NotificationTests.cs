using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class NotificationTests
{
    [Theory]
    [InlineData(NotificationChannel.Sms)]
    [InlineData(NotificationChannel.Push)]
    [InlineData(NotificationChannel.WhatsApp)]
    public void Create_WithUnreachableChannel_Throws(NotificationChannel channel)
    {
        Assert.Throws<ArgumentException>(() => Notification.Create(
            Guid.NewGuid(), NotificationType.LeaveApproved, channel, "Subject", "Body", null, null));
    }

    [Fact]
    public void Create_WithEmptyRecipient_Throws()
    {
        Assert.Throws<ArgumentException>(() => Notification.Create(
            Guid.Empty, NotificationType.LeaveApproved, NotificationChannel.InApp, "Subject", "Body", null, null));
    }

    [Fact]
    public void Create_Valid_StartsPendingAndUnread()
    {
        var notification = Notification.Create(
            Guid.NewGuid(), NotificationType.LeaveApproved, NotificationChannel.InApp, "Subject", "Body", "LeaveRequest", Guid.NewGuid());

        Assert.Equal(NotificationDeliveryStatus.Pending, notification.Status);
        Assert.False(notification.IsRead);
        Assert.Null(notification.ReadAt);
        Assert.Null(notification.SentAt);
    }

    [Fact]
    public void MarkSent_ThenMarkSentAgain_Throws()
    {
        var notification = Notification.Create(Guid.NewGuid(), NotificationType.LeaveApproved, NotificationChannel.InApp, "S", "B", null, null);
        var now = DateTimeOffset.UtcNow;

        notification.MarkSent(now);

        Assert.Equal(NotificationDeliveryStatus.Sent, notification.Status);
        Assert.Equal(now, notification.SentAt);
        Assert.Throws<InvalidOperationException>(() => notification.MarkSent(now));
    }

    [Fact]
    public void MarkFailed_OnAlreadySent_Throws()
    {
        var notification = Notification.Create(Guid.NewGuid(), NotificationType.LeaveApproved, NotificationChannel.Email, "S", "B", null, null);
        notification.MarkSent(DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(notification.MarkFailed);
    }

    [Fact]
    public void MarkRead_OnEmailChannel_Throws()
    {
        var notification = Notification.Create(Guid.NewGuid(), NotificationType.LeaveApproved, NotificationChannel.Email, "S", "B", null, null);

        Assert.Throws<InvalidOperationException>(() => notification.MarkRead(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void MarkRead_OnInApp_SetsIsReadAndReadAt()
    {
        var notification = Notification.Create(Guid.NewGuid(), NotificationType.LeaveApproved, NotificationChannel.InApp, "S", "B", null, null);
        var readAt = DateTimeOffset.UtcNow;

        notification.MarkRead(readAt);

        Assert.True(notification.IsRead);
        Assert.Equal(readAt, notification.ReadAt);
    }

    [Fact]
    public void MarkRead_Twice_Throws()
    {
        var notification = Notification.Create(Guid.NewGuid(), NotificationType.LeaveApproved, NotificationChannel.InApp, "S", "B", null, null);
        notification.MarkRead(DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => notification.MarkRead(DateTimeOffset.UtcNow));
    }
}
