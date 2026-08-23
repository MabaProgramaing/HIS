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

    public int FailedLoginAttempts { get; private set; }

    public DateTimeOffset? LockedUntil { get; private set; }

    public bool IsLockedOut => LockedUntil is { } lockedUntil && lockedUntil > DateTimeOffset.UtcNow;

    private const int LockoutThreshold = 5;

    private static readonly TimeSpan[] LockoutSteps =
    [
        TimeSpan.FromMinutes(1),
        TimeSpan.FromMinutes(5),
        TimeSpan.FromMinutes(15),
        TimeSpan.FromMinutes(30)
    ];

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

    public void RegisterFailedLoginAttempt()
    {
        FailedLoginAttempts++;

        if (FailedLoginAttempts < LockoutThreshold)
            return;

        var stepIndex = Math.Min(FailedLoginAttempts - LockoutThreshold, LockoutSteps.Length - 1);
        LockedUntil = DateTimeOffset.UtcNow.Add(LockoutSteps[stepIndex]);
    }

    public void RegisterSuccessfulLogin()
    {
        FailedLoginAttempts = 0;
        LockedUntil = null;
    }
}
