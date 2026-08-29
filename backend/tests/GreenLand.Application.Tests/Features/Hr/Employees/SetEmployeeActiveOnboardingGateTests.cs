using GreenLand.Application.Features.Hr.Employees.Commands.SetEmployeeActive;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.Employees;

/// <summary>
/// P1 gap-analysis finding (docs/backend/HR/2026-08-28-hr-spec-gap-analysis-and-execution-plan.md):
/// <see cref="SetEmployeeActiveCommandHandler"/> was previously a bare toggle with no awareness of the
/// employee's onboarding checklist at all. Scoped to real (re)activation through this handler -- a
/// brand-new hire still starts <c>IsActive = true</c> at <see cref="Employee.Create"/> and never passes
/// through here on day one, a separate, deeper question this fix deliberately does not touch (see the
/// handler's own doc comment). Confirmed via grep to have had zero test coverage before this file.
/// </summary>
public sealed class SetEmployeeActiveOnboardingGateTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _employeeId;

    public SetEmployeeActiveOnboardingGateTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create("POS-ONB", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();

        var employee = Employee.Create(
            "ONB-GATE", PersonName.Create("Test", "OnboardingGate"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2026, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);
        employee.Deactivate();

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, employee);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _employeeId = employee.Id;
    }

    private OnboardingTaskInstance AddTask(Guid instanceId, bool isMandatory, OnboardingTaskStatus status)
    {
        var task = OnboardingTaskInstance.Create(instanceId, "Task", null, "HR", new DateOnly(2026, 1, 10), isMandatory, null, 1);

        switch (status)
        {
            case OnboardingTaskStatus.Completed:
                task.Complete("HR", DateTimeOffset.UtcNow, null);
                break;
            case OnboardingTaskStatus.Skipped:
                task.Skip("HR", DateTimeOffset.UtcNow, "Not applicable");
                break;
        }

        _fixture.DbContext.OnboardingTaskInstances.Add(task);
        return task;
    }

    private SetEmployeeActiveCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ActivateWithNoOnboardingInstance_Succeeds()
    {
        var result = await CreateHandler().Handle(new SetEmployeeActiveCommand(_employeeId, true), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(_fixture.DbContext.Employees.Single(e => e.Id == _employeeId).IsActive);
    }

    [Fact]
    public async Task Handle_ActivateWithAnInProgressMandatoryTaskStillPending_IsBlocked()
    {
        var template = OnboardingTemplate.Create("Standard", null, null, null, null, null);
        _fixture.DbContext.OnboardingTemplates.Add(template);
        var instance = OnboardingInstance.Create(_employeeId, template.Id, new DateOnly(2026, 1, 1));
        _fixture.DbContext.OnboardingInstances.Add(instance);
        AddTask(instance.Id, isMandatory: true, OnboardingTaskStatus.Pending);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new SetEmployeeActiveCommand(_employeeId, true), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Employee.OnboardingIncomplete", result.FirstError.Code);
        Assert.False(_fixture.DbContext.Employees.Single(e => e.Id == _employeeId).IsActive);
    }

    [Fact]
    public async Task Handle_ActivateWithOnlyANonMandatoryTaskPending_Succeeds()
    {
        var template = OnboardingTemplate.Create("Standard", null, null, null, null, null);
        _fixture.DbContext.OnboardingTemplates.Add(template);
        var instance = OnboardingInstance.Create(_employeeId, template.Id, new DateOnly(2026, 1, 1));
        _fixture.DbContext.OnboardingInstances.Add(instance);
        AddTask(instance.Id, isMandatory: false, OnboardingTaskStatus.Pending);
        AddTask(instance.Id, isMandatory: true, OnboardingTaskStatus.Completed);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new SetEmployeeActiveCommand(_employeeId, true), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(_fixture.DbContext.Employees.Single(e => e.Id == _employeeId).IsActive);
    }

    [Fact]
    public async Task Handle_ActivateWithAllMandatoryTasksResolved_Succeeds()
    {
        var template = OnboardingTemplate.Create("Standard", null, null, null, null, null);
        _fixture.DbContext.OnboardingTemplates.Add(template);
        var instance = OnboardingInstance.Create(_employeeId, template.Id, new DateOnly(2026, 1, 1));
        _fixture.DbContext.OnboardingInstances.Add(instance);
        AddTask(instance.Id, isMandatory: true, OnboardingTaskStatus.Completed);
        AddTask(instance.Id, isMandatory: true, OnboardingTaskStatus.Skipped);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new SetEmployeeActiveCommand(_employeeId, true), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(_fixture.DbContext.Employees.Single(e => e.Id == _employeeId).IsActive);
    }

    [Fact]
    public async Task Handle_DeactivateWithAnIncompleteMandatoryTask_IsNeverBlocked()
    {
        var template = OnboardingTemplate.Create("Standard", null, null, null, null, null);
        _fixture.DbContext.OnboardingTemplates.Add(template);
        var instance = OnboardingInstance.Create(_employeeId, template.Id, new DateOnly(2026, 1, 1));
        _fixture.DbContext.OnboardingInstances.Add(instance);
        AddTask(instance.Id, isMandatory: true, OnboardingTaskStatus.Pending);
        _fixture.DbContext.Employees.Single(e => e.Id == _employeeId).Activate();
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new SetEmployeeActiveCommand(_employeeId, false), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(_fixture.DbContext.Employees.Single(e => e.Id == _employeeId).IsActive);
    }

    public void Dispose() => _fixture.Dispose();
}
