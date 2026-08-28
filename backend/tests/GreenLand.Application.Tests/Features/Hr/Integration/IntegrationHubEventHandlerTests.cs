using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Hr.Integration.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Events;

namespace GreenLand.Application.Tests.Features.Hr.Integration;

/// <summary>
/// Each of the 7 wired-up HR domain events (spec §136-137) is bridged onto the same real
/// transactional outbox Inventory uses -- <see cref="RecordingIntegrationEventPublisher"/> stands in
/// for <c>InProcessIntegrationEventPublisher</c> so these stay unit tests, the same style
/// <c>InventoryDomainEventToOutboxTests</c> uses for its own handlers. The actual "does it write an
/// atomic, retriable <c>OutboxMessage</c> row" behavior is already covered once, generically, by
/// <c>OutboxAndInboxTests</c>; duplicating that here per HR event would just be redundant.
/// </summary>
public sealed class IntegrationHubEventHandlerTests
{
    private readonly RecordingIntegrationEventPublisher _publisher = new();
    private readonly FakeCorrelationContext _correlation = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.CreateVersion7() };

    [Fact]
    public async Task EmployeeCreated_PublishesAVersionedEnvelope()
    {
        var employeeId = Guid.NewGuid();
        var positionId = Guid.NewGuid();
        var domainEvent = new EmployeeCreatedDomainEvent(employeeId, "EMP-0001", positionId, new DateOnly(2026, 1, 1));

        await new EmployeeCreatedIntegrationEventHandler(_publisher, _correlation, _currentUser)
            .Handle(new DomainEventNotification<EmployeeCreatedDomainEvent>(domainEvent), CancellationToken.None);

        var evt = Assert.Single(_publisher.Published);
        Assert.Equal(IntegrationEventTypes.EmployeeCreated, evt.EventType);
        Assert.Equal(IntegrationEventTypes.SchemaVersion, evt.SchemaVersion);
        Assert.Equal("Employee", evt.AggregateType);
        Assert.Equal(employeeId, evt.AggregateId);
        Assert.Equal(_correlation.CorrelationId, evt.CorrelationId);
        Assert.Equal(_currentUser.UserId, evt.ActorId);
        Assert.Equal(positionId.ToString(), evt.Payload["positionId"]);
        Assert.NotEqual(Guid.Empty, evt.EventId);
    }

    [Fact]
    public async Task EmployeeActivated_PublishesEnvelope()
    {
        var employeeId = Guid.NewGuid();
        var domainEvent = new EmployeeActivatedDomainEvent(employeeId);

        await new EmployeeActivatedIntegrationEventHandler(_publisher, _correlation, _currentUser)
            .Handle(new DomainEventNotification<EmployeeActivatedDomainEvent>(domainEvent), CancellationToken.None);

        var evt = Assert.Single(_publisher.Published);
        Assert.Equal(IntegrationEventTypes.EmployeeActivated, evt.EventType);
        Assert.Equal(employeeId, evt.AggregateId);
    }

    [Fact]
    public async Task EmployeeTransferred_PublishesEnvelopeWithOldAndNewPosition()
    {
        var employeeId = Guid.NewGuid();
        var oldPositionId = Guid.NewGuid();
        var newPositionId = Guid.NewGuid();
        var domainEvent = new EmployeeTransferredDomainEvent(employeeId, oldPositionId, newPositionId, null, Guid.NewGuid());

        await new EmployeeTransferredIntegrationEventHandler(_publisher, _correlation, _currentUser)
            .Handle(new DomainEventNotification<EmployeeTransferredDomainEvent>(domainEvent), CancellationToken.None);

        var evt = Assert.Single(_publisher.Published);
        Assert.Equal(IntegrationEventTypes.EmployeeTransferred, evt.EventType);
        Assert.Equal(oldPositionId.ToString(), evt.Payload["oldPositionId"]);
        Assert.Equal(newPositionId.ToString(), evt.Payload["newPositionId"]);
        Assert.False(evt.Payload.ContainsKey("oldManagerId"));
    }

    [Fact]
    public async Task EmployeeTerminated_PublishesEnvelopeWithPreviousStatus()
    {
        var employeeId = Guid.NewGuid();
        var domainEvent = new EmployeeTerminatedDomainEvent(employeeId, EmploymentStatus.Active);

        await new EmployeeTerminatedIntegrationEventHandler(_publisher, _correlation, _currentUser)
            .Handle(new DomainEventNotification<EmployeeTerminatedDomainEvent>(domainEvent), CancellationToken.None);

        var evt = Assert.Single(_publisher.Published);
        Assert.Equal(IntegrationEventTypes.EmployeeTerminated, evt.EventType);
        Assert.Equal("Active", evt.Payload["previousStatus"]);
    }

    [Fact]
    public async Task CredentialExpired_PublishesEnvelope()
    {
        var credentialId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        var domainEvent = new CredentialExpiredDomainEvent(credentialId, employeeId, new DateOnly(2026, 1, 1));

        await new CredentialExpiredIntegrationEventHandler(_publisher, _correlation, _currentUser)
            .Handle(new DomainEventNotification<CredentialExpiredDomainEvent>(domainEvent), CancellationToken.None);

        var evt = Assert.Single(_publisher.Published);
        Assert.Equal(IntegrationEventTypes.CredentialExpired, evt.EventType);
        Assert.Equal("Credential", evt.AggregateType);
        Assert.Equal(credentialId, evt.AggregateId);
        Assert.Equal(employeeId.ToString(), evt.Payload["employeeId"]);
    }

    [Fact]
    public async Task PrivilegeSuspended_PublishesEnvelope()
    {
        var privilegeHistoryId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        var clinicalPrivilegeId = Guid.NewGuid();
        var domainEvent = new PrivilegeSuspendedDomainEvent(privilegeHistoryId, employeeId, clinicalPrivilegeId);

        await new PrivilegeSuspendedIntegrationEventHandler(_publisher, _correlation, _currentUser)
            .Handle(new DomainEventNotification<PrivilegeSuspendedDomainEvent>(domainEvent), CancellationToken.None);

        var evt = Assert.Single(_publisher.Published);
        Assert.Equal(IntegrationEventTypes.PrivilegeSuspended, evt.EventType);
        Assert.Equal(privilegeHistoryId, evt.AggregateId);
    }

    [Fact]
    public async Task PayrollFinalized_PublishesEnvelopeWithFacilityId()
    {
        var payrollRunId = Guid.NewGuid();
        var facilityId = Guid.NewGuid();
        var domainEvent = new PayrollFinalizedDomainEvent(
            payrollRunId, facilityId, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), DateTimeOffset.UtcNow);

        await new PayrollFinalizedIntegrationEventHandler(_publisher, _correlation, _currentUser)
            .Handle(new DomainEventNotification<PayrollFinalizedDomainEvent>(domainEvent), CancellationToken.None);

        var evt = Assert.Single(_publisher.Published);
        Assert.Equal(IntegrationEventTypes.PayrollFinalized, evt.EventType);
        Assert.Equal("PayrollRun", evt.AggregateType);
        Assert.Equal(payrollRunId, evt.AggregateId);
        Assert.Equal(facilityId, evt.FacilityId);
    }
}
