using GreenLand.Domain.Common;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Domain.Entities.Shared;

public sealed class AppUser : AuditableEntity
{
    public string Username { get; private set; } = null!;

    public string PasswordHash { get; private set; } = null!;

    public PersonName Name { get; private set; } = null!;

    public ContactInfo ContactInfo { get; private set; } = null!;

    public bool IsActive { get; private set; }

    /// <summary>
    /// Codes of the module apps (e.g. "shell", "emr", "billing") this user may open.
    /// A minimal stand-in for full RBAC — enough to drive the SSO app launcher and JWT
    /// permission claims without committing to a Role/Permission schema in the foundation.
    /// </summary>
    private readonly List<string> _moduleAccess = [];

    public IReadOnlyCollection<string> ModuleAccess => _moduleAccess;

    private AppUser()
    {
    }

    public static AppUser Create(
        string username,
        string passwordHash,
        PersonName name,
        ContactInfo contactInfo,
        IEnumerable<string>? moduleAccess = null)
    {
        if (string.IsNullOrWhiteSpace(username))
            throw new ArgumentException("Username is required.", nameof(username));

        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new ArgumentException("Password hash is required.", nameof(passwordHash));

        var user = new AppUser
        {
            Username = username.Trim(),
            PasswordHash = passwordHash,
            Name = name,
            ContactInfo = contactInfo,
            IsActive = true
        };

        if (moduleAccess is not null)
            user._moduleAccess.AddRange(moduleAccess.Select(m => m.Trim().ToLowerInvariant()).Distinct());

        user.AddDomainEvent(new AppUserCreatedDomainEvent(user.Id));

        return user;
    }

    public void Deactivate() => IsActive = false;
}
