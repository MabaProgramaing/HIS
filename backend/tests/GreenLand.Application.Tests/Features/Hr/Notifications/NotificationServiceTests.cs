using GreenLand.Application.Features.Hr.Notifications;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Hr.Notifications;

/// <summary>
/// Exercises <see cref="NotificationService"/> against a real (SQLite in-memory) ApplicationDbContext --
/// the same pattern <c>CompensationWorkflowRetrofitTests</c> uses for the Workflow Engine -- so these tests
/// prove the real EF mapping/query for <see cref="Notification"/> works, not just an in-memory fake.
/// </summary>
public sealed class NotificationServiceTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture;
    private readonly FakeEmailService _emailService = new();

    public NotificationServiceTests()
    {
        _fixture = new SqliteInMemoryFixture();
    }

    private NotificationService CreateService() =>
        new(_fixture.DbContext, _emailService, new FakeDateTimeProvider(), NullLogger<NotificationService>.Instance);

    private Guid CreateEmployee(string? workEmail, string? personalEmail = null)
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, orgUnit, job, position);
        _fixture.DbContext.SaveChanges();

        var employee = Employee.Create(
            "EMP1", PersonName.Create("Sara", "Youssef"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m,
            workEmail: workEmail, personalEmail: personalEmail);

        _fixture.DbContext.Employees.Add(employee);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return employee.Id;
    }

    [Fact]
    public async Task NotifyAsync_AlwaysCreatesInAppNotification_SentImmediately()
    {
        var employeeId = CreateEmployee(workEmail: null);
        var service = CreateService();

        await service.NotifyAsync(employeeId, NotificationType.LeaveApproved, "Subject", "Body", sendEmail: false, cancellationToken: CancellationToken.None);

        var notifications = _fixture.DbContext.Notifications.ToList();
        var inApp = Assert.Single(notifications);

        Assert.Equal(NotificationChannel.InApp, inApp.Channel);
        Assert.Equal(NotificationDeliveryStatus.Sent, inApp.Status);
        Assert.NotNull(inApp.SentAt);
        Assert.False(inApp.IsRead);
    }

    [Fact]
    public async Task NotifyAsync_SendEmailTrueWithWorkEmailOnFile_AlsoCreatesSentEmailNotification()
    {
        var employeeId = CreateEmployee(workEmail: "sara.youssef@example.com");
        var service = CreateService();

        await service.NotifyAsync(employeeId, NotificationType.LeaveApproved, "Subject", "Body", sendEmail: true, cancellationToken: CancellationToken.None);

        var notifications = _fixture.DbContext.Notifications.ToList();
        Assert.Equal(2, notifications.Count);

        var emailNotification = Assert.Single(notifications, n => n.Channel == NotificationChannel.Email);
        Assert.Equal(NotificationDeliveryStatus.Sent, emailNotification.Status);
        Assert.NotNull(emailNotification.SentAt);
        Assert.Single(_emailService.SentEmails);
    }

    [Fact]
    public async Task NotifyAsync_SendEmailTrueButNoEmailOnFile_OnlyCreatesInAppNotification()
    {
        var employeeId = CreateEmployee(workEmail: null, personalEmail: null);
        var service = CreateService();

        await service.NotifyAsync(employeeId, NotificationType.LeaveApproved, "Subject", "Body", sendEmail: true, cancellationToken: CancellationToken.None);

        var notifications = _fixture.DbContext.Notifications.ToList();
        var only = Assert.Single(notifications);
        Assert.Equal(NotificationChannel.InApp, only.Channel);
        Assert.Empty(_emailService.SentEmails);
    }

    [Fact]
    public async Task NotifyAsync_EmailSendThrows_MarksEmailRowFailed_ButDoesNotThrowAndKeepsInAppRow()
    {
        var employeeId = CreateEmployee(workEmail: "sara.youssef@example.com");
        _emailService.ShouldThrow = true;
        var service = CreateService();

        var exception = await Record.ExceptionAsync(() => service.NotifyAsync(
            employeeId, NotificationType.LeaveApproved, "Subject", "Body", sendEmail: true, cancellationToken: CancellationToken.None));

        Assert.Null(exception);

        var notifications = _fixture.DbContext.Notifications.ToList();
        Assert.Equal(2, notifications.Count);

        var inApp = Assert.Single(notifications, n => n.Channel == NotificationChannel.InApp);
        Assert.Equal(NotificationDeliveryStatus.Sent, inApp.Status);

        var email = Assert.Single(notifications, n => n.Channel == NotificationChannel.Email);
        Assert.Equal(NotificationDeliveryStatus.Failed, email.Status);
        Assert.Null(email.SentAt);
    }

    [Fact]
    public async Task NotifyAsync_ForUnknownEmployee_DoesNotThrow()
    {
        var service = CreateService();

        var exception = await Record.ExceptionAsync(() => service.NotifyAsync(
            Guid.NewGuid(), NotificationType.LeaveApproved, "Subject", "Body", sendEmail: true, cancellationToken: CancellationToken.None));

        Assert.Null(exception);
    }

    [Fact]
    public async Task NotifyAsync_PersistsReferenceEntityFields_ForDedupLookups()
    {
        var employeeId = CreateEmployee(workEmail: null);
        var service = CreateService();
        var referenceId = Guid.NewGuid();

        await service.NotifyAsync(
            employeeId, NotificationType.CredentialExpiring, "Subject", "Body", sendEmail: false,
            referenceEntityType: "Credential", referenceEntityId: referenceId, cancellationToken: CancellationToken.None);

        var notification = Assert.Single(_fixture.DbContext.Notifications.ToList());
        Assert.Equal("Credential", notification.ReferenceEntityType);
        Assert.Equal(referenceId, notification.ReferenceEntityId);
    }

    public void Dispose() => _fixture.Dispose();
}
