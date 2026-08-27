using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class PrivilegeHistoryTests
{
    [Fact]
    public void Suspend_WhenActive_RaisesPrivilegeSuspendedDomainEvent()
    {
        var employeeId = Guid.NewGuid();
        var clinicalPrivilegeId = Guid.NewGuid();
        var history = PrivilegeHistory.Create(employeeId, clinicalPrivilegeId, null, new DateOnly(2024, 1, 1), null, null);
        history.ClearDomainEvents();

        history.Suspend();

        var domainEvent = Assert.Single(history.DomainEvents);
        var suspended = Assert.IsType<PrivilegeSuspendedDomainEvent>(domainEvent);
        Assert.Equal(history.Id, suspended.PrivilegeHistoryId);
        Assert.Equal(employeeId, suspended.EmployeeId);
        Assert.Equal(clinicalPrivilegeId, suspended.ClinicalPrivilegeId);
    }

    [Fact]
    public void Suspend_WhenAlreadySuspended_ThrowsAndRaisesNoAdditionalEvent()
    {
        var history = PrivilegeHistory.Create(Guid.NewGuid(), Guid.NewGuid(), null, new DateOnly(2024, 1, 1), null, null);
        history.Suspend();
        history.ClearDomainEvents();

        Assert.Throws<InvalidOperationException>(() => history.Suspend());
        Assert.Empty(history.DomainEvents);
    }
}
