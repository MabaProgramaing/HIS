using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class CredentialExpiredDomainEvent(Guid credentialId, Guid employeeId, DateOnly? expiryDate) : IDomainEvent
{
    public Guid CredentialId { get; } = credentialId;

    public Guid EmployeeId { get; } = employeeId;

    public DateOnly? ExpiryDate { get; } = expiryDate;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
