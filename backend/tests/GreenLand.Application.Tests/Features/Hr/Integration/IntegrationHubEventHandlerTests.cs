using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Hr.Integration.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Events;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Hr.Integration;

/// <summary>
/// Each of the 7 wired-up HR domain events gets exactly one durable <see cref="IntegrationMessageLog"/>
/// row (spec §136-137) -- invoked directly here the same way <c>EncounterDomainEventHandlerTests</c>
/// exercises EMR's own domain-event handlers, since MediatR dispatch is post-commit and never runs
/// inside a command-handler test (see that file's own doc comment).
/// </summary>
public sealed class IntegrationHubEventHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    [Fact]
    public async Task EmployeeCreated_WritesDeliveredLogRow()
    {
        var employeeId = Guid.NewGuid();
        var positionId = Guid.NewGuid();
        var domainEvent = new EmployeeCreatedDomainEvent(employeeId, "EMP-0001", positionId, new DateOnly(2026, 1, 1));

        await new EmployeeCreatedIntegrationEventHandler(_fixture.DbContext)
            .Handle(new DomainEventNotification<EmployeeCreatedDomainEvent>(domainEvent), CancellationToken.None);

        var log = await _fixture.DbContext.IntegrationMessageLogs.SingleAsync();
        Assert.Equal("HR", log.SourceSystem);
        Assert.Equal("Identity/EMR", log.TargetSystem);
        Assert.Equal(IntegrationEventTypes.EmployeeCreated, log.EventType);
        Assert.Equal(IntegrationMessageStatus.Delivered, log.Status);
        Assert.Equal(0, log.RetryCount);
        Assert.NotEqual(Guid.Empty, log.CorrelationId);
        Assert.Contains(employeeId.ToString(), log.Payload);
        Assert.Contains(positionId.ToString(), log.Payload);
    }

    [Fact]
    public async Task EmployeeActivated_WritesLogRow()
    {
        var employeeId = Guid.NewGuid();
        var domainEvent = new EmployeeActivatedDomainEvent(employeeId);

        await new EmployeeActivatedIntegrationEventHandler(_fixture.DbContext)
            .Handle(new DomainEventNotification<EmployeeActivatedDomainEvent>(domainEvent), CancellationToken.None);

        var log = await _fixture.DbContext.IntegrationMessageLogs.SingleAsync();
        Assert.Equal(IntegrationEventTypes.EmployeeActivated, log.EventType);
        Assert.Contains(employeeId.ToString(), log.Payload);
    }

    [Fact]
    public async Task EmployeeTransferred_WritesLogRowWithOldAndNewPosition()
    {
        var employeeId = Guid.NewGuid();
        var oldPositionId = Guid.NewGuid();
        var newPositionId = Guid.NewGuid();
        var domainEvent = new EmployeeTransferredDomainEvent(employeeId, oldPositionId, newPositionId, null, Guid.NewGuid());

        await new EmployeeTransferredIntegrationEventHandler(_fixture.DbContext)
            .Handle(new DomainEventNotification<EmployeeTransferredDomainEvent>(domainEvent), CancellationToken.None);

        var log = await _fixture.DbContext.IntegrationMessageLogs.SingleAsync();
        Assert.Equal("EMR/HIS", log.TargetSystem);
        Assert.Equal(IntegrationEventTypes.EmployeeTransferred, log.EventType);
        Assert.Contains(oldPositionId.ToString(), log.Payload);
        Assert.Contains(newPositionId.ToString(), log.Payload);
    }

    [Fact]
    public async Task EmployeeTerminated_WritesLogRowWithPreviousStatus()
    {
        var employeeId = Guid.NewGuid();
        var domainEvent = new EmployeeTerminatedDomainEvent(employeeId, EmploymentStatus.Active);

        await new EmployeeTerminatedIntegrationEventHandler(_fixture.DbContext)
            .Handle(new DomainEventNotification<EmployeeTerminatedDomainEvent>(domainEvent), CancellationToken.None);

        var log = await _fixture.DbContext.IntegrationMessageLogs.SingleAsync();
        Assert.Equal("Identity/EMR", log.TargetSystem);
        Assert.Equal(IntegrationEventTypes.EmployeeTerminated, log.EventType);
        Assert.Contains("Active", log.Payload);
    }

    [Fact]
    public async Task CredentialExpired_WritesLogRow()
    {
        var credentialId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        var domainEvent = new CredentialExpiredDomainEvent(credentialId, employeeId, new DateOnly(2026, 1, 1));

        await new CredentialExpiredIntegrationEventHandler(_fixture.DbContext)
            .Handle(new DomainEventNotification<CredentialExpiredDomainEvent>(domainEvent), CancellationToken.None);

        var log = await _fixture.DbContext.IntegrationMessageLogs.SingleAsync();
        Assert.Equal("EMR/HIS", log.TargetSystem);
        Assert.Equal(IntegrationEventTypes.CredentialExpired, log.EventType);
        Assert.Contains(credentialId.ToString(), log.Payload);
        Assert.Contains(employeeId.ToString(), log.Payload);
    }

    [Fact]
    public async Task PrivilegeSuspended_WritesLogRow()
    {
        var privilegeHistoryId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        var clinicalPrivilegeId = Guid.NewGuid();
        var domainEvent = new PrivilegeSuspendedDomainEvent(privilegeHistoryId, employeeId, clinicalPrivilegeId);

        await new PrivilegeSuspendedIntegrationEventHandler(_fixture.DbContext)
            .Handle(new DomainEventNotification<PrivilegeSuspendedDomainEvent>(domainEvent), CancellationToken.None);

        var log = await _fixture.DbContext.IntegrationMessageLogs.SingleAsync();
        Assert.Equal("EMR/HIS", log.TargetSystem);
        Assert.Equal(IntegrationEventTypes.PrivilegeSuspended, log.EventType);
        Assert.Contains(privilegeHistoryId.ToString(), log.Payload);
    }

    [Fact]
    public async Task PayrollFinalized_WritesLogRow()
    {
        var payrollRunId = Guid.NewGuid();
        var facilityId = Guid.NewGuid();
        var domainEvent = new PayrollFinalizedDomainEvent(
            payrollRunId, facilityId, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), DateTimeOffset.UtcNow);

        await new PayrollFinalizedIntegrationEventHandler(_fixture.DbContext)
            .Handle(new DomainEventNotification<PayrollFinalizedDomainEvent>(domainEvent), CancellationToken.None);

        var log = await _fixture.DbContext.IntegrationMessageLogs.SingleAsync();
        Assert.Equal("Finance", log.TargetSystem);
        Assert.Equal(IntegrationEventTypes.PayrollFinalized, log.EventType);
        Assert.Contains(payrollRunId.ToString(), log.Payload);
    }

    public void Dispose() => _fixture.Dispose();
}
