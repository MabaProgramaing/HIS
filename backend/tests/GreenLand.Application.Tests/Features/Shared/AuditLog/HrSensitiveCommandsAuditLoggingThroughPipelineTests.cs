using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.CreateDisciplinaryCase;
using GreenLand.Application.Features.Hr.FacilityBankAccounts.Commands.CreateFacilityBankAccount;
using GreenLand.Application.Features.Hr.Offboarding.Commands.CreateOffboardingCase;
using GreenLand.Application.Features.Hr.PayrollRuns.Commands.CreatePayrollRun;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Shared.AuditLog;

/// <summary>
/// Covers the P0 gap-analysis finding (docs/backend/HR/2026-08-28-hr-spec-gap-analysis-and-execution-plan.md)
/// that zero HR commands implemented <c>IAuditableAction</c> -- payroll approvals, terminations, disciplinary
/// actions, and bank-info changes left no audit trail. Mirrors <see cref="AuditLoggingBehaviorThroughPipelineTests"/>'
/// real-MediatR-pipeline approach (not calling handlers directly, which would bypass the behavior entirely):
/// one representative command per one of the four newly-wired categories proves the wiring actually works
/// end to end, since the interface itself is uniform/mechanical across all 47 commands it was added to.
/// </summary>
public sealed class HrSensitiveCommandsAuditLoggingThroughPipelineTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly ServiceProvider _provider;
    private readonly FakeCurrentUserService _currentUser;
    private readonly Guid _knownUserId = Guid.NewGuid();
    private readonly Guid _facilityId;
    private readonly Guid _positionId;

    public HrSensitiveCommandsAuditLoggingThroughPipelineTests()
    {
        var organization = Organization.Create("ORG", "GreenLand");
        var facility = Facility.Create(organization.Id, "MAIN", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Operations");
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "Operations", OrgUnitType.Department);
        var job = Job.Create("J1", "Staff", jobFamily.Id);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, orgUnit, job, position);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;
        _positionId = position.Id;

        _currentUser = new FakeCurrentUserService { UserId = _knownUserId };

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IUnitOfWork>(_fixture.UnitOfWork);
        services.AddSingleton<IApplicationDbContext>(_fixture.DbContext);
        services.AddSingleton<ICurrentUserService>(_currentUser);
        services.AddSingleton<IDateTimeProvider>(new FakeDateTimeProvider());
        services.AddSingleton(typeof(Microsoft.Extensions.Logging.ILogger<>), typeof(NullLogger<>));
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(CreatePayrollRunCommand).Assembly);
            cfg.AddOpenBehavior(typeof(TransactionBehavior<,>));
            cfg.AddOpenBehavior(typeof(AuditLoggingBehavior<,>));
        });

        _provider = services.BuildServiceProvider();
    }

    private Guid CreateEmployee(string number)
    {
        var employee = Employee.Create(
            number, PersonName.Create("Test", number), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, _positionId, 1m);
        _fixture.DbContext.Employees.Add(employee);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return employee.Id;
    }

    [Fact]
    public async Task CreatePayrollRunCommand_OnSuccess_WritesAuditLogRow()
    {
        var sender = _provider.GetRequiredService<ISender>();

        var result = await sender.Send(new CreatePayrollRunCommand(
            "PR-AUDIT-1", _facilityId, PayrollRunType.Regular, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), null));

        Assert.True(result.IsSuccess);

        var rows = await _fixture.DbContext.AuditLogs.ToListAsync();
        var row = Assert.Single(rows);
        Assert.Equal(_knownUserId, row.UserId);
        Assert.Equal(nameof(CreatePayrollRunCommand), row.Action);
        Assert.Equal("PayrollRun", row.EntityName);
        Assert.Equal(result.Value.ToString(), row.EntityId);
    }

    [Fact]
    public async Task CreateOffboardingCaseCommand_OnSuccess_WritesAuditLogRow()
    {
        var employeeId = CreateEmployee("EMP-OFF-1");
        var sender = _provider.GetRequiredService<ISender>();

        var result = await sender.Send(new CreateOffboardingCaseCommand(
            employeeId, TerminationReason.Resignation, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), "HR Officer"));

        Assert.True(result.IsSuccess);

        var rows = await _fixture.DbContext.AuditLogs.ToListAsync();
        var row = Assert.Single(rows);
        Assert.Equal(nameof(CreateOffboardingCaseCommand), row.Action);
        Assert.Equal("OffboardingCase", row.EntityName);
        Assert.Equal(result.Value.ToString(), row.EntityId);
    }

    [Fact]
    public async Task CreateDisciplinaryCaseCommand_OnSuccess_WritesAuditLogRow()
    {
        var employeeId = CreateEmployee("EMP-DISC-1");
        var sender = _provider.GetRequiredService<ISender>();

        var result = await sender.Send(new CreateDisciplinaryCaseCommand(
            employeeId, "Manager", new DateOnly(2026, 11, 1), "Repeated tardiness.", DisciplinarySeverity.Minor));

        Assert.True(result.IsSuccess);

        var rows = await _fixture.DbContext.AuditLogs.ToListAsync();
        var row = Assert.Single(rows);
        Assert.Equal(nameof(CreateDisciplinaryCaseCommand), row.Action);
        Assert.Equal("DisciplinaryCase", row.EntityName);
        Assert.Equal(result.Value.ToString(), row.EntityId);
    }

    [Fact]
    public async Task CreateFacilityBankAccountCommand_OnSuccess_WritesAuditLogRow()
    {
        var sender = _provider.GetRequiredService<ISender>();

        var result = await sender.Send(new CreateFacilityBankAccountCommand(_facilityId, "First National", "123456789", null));

        Assert.True(result.IsSuccess);

        var rows = await _fixture.DbContext.AuditLogs.ToListAsync();
        var row = Assert.Single(rows);
        Assert.Equal(nameof(CreateFacilityBankAccountCommand), row.Action);
        Assert.Equal("FacilityBankAccount", row.EntityName);
        Assert.Equal(result.Value.ToString(), row.EntityId);
    }

    public void Dispose()
    {
        _provider.Dispose();
        _fixture.Dispose();
    }
}
