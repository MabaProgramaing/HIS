using GreenLand.Application.Features.Hr.Notifications;
using GreenLand.Application.Features.Hr.Workflows.Runtime;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Hr.Workflows;

/// <summary>
/// Exercises the Escalation Engine's real notification dispatch (spec §103) end to end against a real
/// (SQLite in-memory) ApplicationDbContext, the same pattern <c>CompensationWorkflowRetrofitTests</c> uses
/// for the Generic Workflow Engine -- proving <see cref="WorkflowEscalationNotifier.NotifyEscalatedStepsAsync"/>
/// actually notifies both the step's eligible approver(s) and every Administrator-role holder (this
/// codebase's "Higher Authority" convention), not just that <c>EvaluateSlaBreachesAsync</c> flags the step.
/// </summary>
public sealed class WorkflowEscalationNotificationTests : IDisposable
{
    private const string HrRole = "HR";
    private const string AdministratorRole = "Administrator";

    private readonly SqliteInMemoryFixture _fixture;
    private readonly MutableDateTimeProvider _clock = new(DateTimeOffset.UtcNow);
    private readonly WorkflowRuntimeService _workflowRuntime;
    private readonly FakeEmailService _emailService = new();
    private readonly Guid _requesterEmployeeId;
    private readonly Guid _hrApproverEmployeeId;
    private readonly Guid _administratorEmployeeId;

    public WorkflowEscalationNotificationTests()
    {
        _fixture = new SqliteInMemoryFixture();
        _workflowRuntime = new WorkflowRuntimeService(_fixture.DbContext, _fixture.UnitOfWork, _clock);

        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, orgUnit, job, position);
        _fixture.DbContext.SaveChanges();

        var requester = Employee.Create(
            "EMP1", PersonName.Create("Sara", "Youssef"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        var hrRole = Role.Create(HrRole, "HR reviewers");
        var hrUser = AppUser.Create("hr.reviewer", "hashed:x", PersonName.Create("Huda", "Rashid"), ContactInfo.Create("hr.reviewer@greenland.local"));
        hrUser.AssignRole(hrRole);
        var hrApprover = Employee.Create(
            "EMP2", PersonName.Create("Huda", "Rashid"), Gender.Female, new DateOnly(1985, 1, 1),
            new DateOnly(2018, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        var adminRole = Role.Create(AdministratorRole, "System administrators");
        var adminUser = AppUser.Create("sysadmin", "hashed:x", PersonName.Create("Adam", "Nabil"), ContactInfo.Create("sysadmin@greenland.local"));
        adminUser.AssignRole(adminRole);
        var administrator = Employee.Create(
            "EMP3", PersonName.Create("Adam", "Nabil"), Gender.Male, new DateOnly(1980, 1, 1),
            new DateOnly(2015, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        _fixture.DbContext.AddRange(hrRole, adminRole, hrUser, adminUser, requester, hrApprover, administrator);
        _fixture.DbContext.SaveChanges();

        hrApprover.LinkUserAccount(hrUser.Id);
        administrator.LinkUserAccount(adminUser.Id);
        _fixture.DbContext.Update(hrApprover);
        _fixture.DbContext.Update(administrator);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _requesterEmployeeId = requester.Id;
        _hrApproverEmployeeId = hrApprover.Id;
        _administratorEmployeeId = administrator.Id;

        PublishOneStepHrWorkflow();
    }

    private void PublishOneStepHrWorkflow()
    {
        var definition = WorkflowDefinition.Create("Test.Escalation.Approval", "Test Escalation Workflow", null, "TestEntity");

        definition.AddStep(
            1, "HR Review", WorkflowApprovalMode.Sequential, 1, WorkflowApproverSourceType.Role,
            HrRole, null, null, 1, null, WorkflowStepConditionEffect.None);

        definition.Activate();

        _fixture.DbContext.WorkflowDefinitions.Add(definition);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private NotificationService CreateNotificationService() =>
        new(_fixture.DbContext, _emailService, _clock, NullLogger<NotificationService>.Instance);

    [Fact]
    public async Task OverdueStep_IsEscalatedAndNotifiesEligibleApproverAndAdministrators()
    {
        var startResult = await _workflowRuntime.StartAsync(
            "Test.Escalation.Approval", "TestEntity", Guid.NewGuid(), _requesterEmployeeId, new Dictionary<string, object?>(), CancellationToken.None);

        Assert.True(startResult.IsSuccess);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        // The 1-hour SLA hasn't elapsed yet -- nothing should be escalated.
        var tooEarly = await _workflowRuntime.EvaluateSlaBreachesAsync(CancellationToken.None);
        Assert.Empty(tooEarly);

        // Simulate 2 hours passing (no real Thread.Sleep) -- now the SLA has elapsed.
        _clock.UtcNow = _clock.UtcNow.AddHours(2);

        var escalated = await _workflowRuntime.EvaluateSlaBreachesAsync(CancellationToken.None);
        var stepInstanceId = Assert.Single(escalated);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var stepInstance = await _fixture.UnitOfWork.Repository<WorkflowStepInstance>().GetByIdAsync(stepInstanceId, CancellationToken.None);
        Assert.Equal(WorkflowStepStatus.Escalated, stepInstance!.Status);

        var notificationService = CreateNotificationService();
        await WorkflowEscalationNotifier.NotifyEscalatedStepsAsync(
            escalated, _workflowRuntime, _fixture.DbContext, notificationService, _clock, CancellationToken.None);

        var notifications = _fixture.DbContext.Notifications.ToList();
        var recipientIds = notifications.Select(n => n.RecipientEmployeeId).Distinct().ToList();

        Assert.Contains(_hrApproverEmployeeId, recipientIds);
        Assert.Contains(_administratorEmployeeId, recipientIds);
        Assert.DoesNotContain(_requesterEmployeeId, recipientIds);

        Assert.All(notifications, n =>
        {
            Assert.Equal(NotificationType.WorkflowStepEscalated, n.Type);
            Assert.Equal("WorkflowStepInstance", n.ReferenceEntityType);
            Assert.Equal(stepInstanceId, n.ReferenceEntityId);
            Assert.Contains("overdue", n.Body, StringComparison.OrdinalIgnoreCase);
        });
    }

    [Fact]
    public async Task NoEscalatedSteps_NotifiesNobody()
    {
        var notificationService = CreateNotificationService();

        await WorkflowEscalationNotifier.NotifyEscalatedStepsAsync(
            [], _workflowRuntime, _fixture.DbContext, notificationService, _clock, CancellationToken.None);

        Assert.Empty(_fixture.DbContext.Notifications.ToList());
    }

    public void Dispose() => _fixture.Dispose();
}
