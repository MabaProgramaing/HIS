using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class CredentialTests
{
    [Fact]
    public void MarkExpired_WhenVerified_RaisesCredentialExpiredDomainEvent()
    {
        var employeeId = Guid.NewGuid();
        var expiryDate = new DateOnly(2025, 1, 1);
        var credential = Credential.Create(
            employeeId, CredentialCategory.ProfessionalLicense, "LIC-1", "Ministry of Health", null,
            new DateOnly(2020, 1, 1), expiryDate, null, null);
        credential.SubmitForVerification();
        credential.MarkVerified("Dr. Reviewer", DateTimeOffset.UtcNow, null, null, true);
        credential.ClearDomainEvents();

        credential.MarkExpired();

        var domainEvent = Assert.Single(credential.DomainEvents);
        var expired = Assert.IsType<CredentialExpiredDomainEvent>(domainEvent);
        Assert.Equal(credential.Id, expired.CredentialId);
        Assert.Equal(employeeId, expired.EmployeeId);
        Assert.Equal(expiryDate, expired.ExpiryDate);
    }

    [Fact]
    public void MarkExpired_WhenDraft_ThrowsAndRaisesNoEvent()
    {
        var credential = Credential.Create(
            Guid.NewGuid(), CredentialCategory.ProfessionalLicense, "LIC-2", "Ministry of Health", null,
            new DateOnly(2020, 1, 1), new DateOnly(2025, 1, 1), null, null);

        Assert.Throws<InvalidOperationException>(() => credential.MarkExpired());
        Assert.Empty(credential.DomainEvents);
    }
}
