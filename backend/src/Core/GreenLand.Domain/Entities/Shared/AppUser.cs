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

    private readonly List<Role> _roles = [];

    public IReadOnlyCollection<Role> Roles => _roles;

    /// <summary>Union of every permission code granted by the user's roles. Requires Roles.Permissions to be loaded.</summary>
    public IReadOnlyCollection<string> EffectivePermissionCodes =>
        _roles.SelectMany(r => r.Permissions).Select(p => p.Code).Distinct().ToList();

    /// <summary>Module codes (e.g. "shell", "emr") derived from "module:*" permissions, for the SSO app launcher.</summary>
    public IReadOnlyCollection<string> ModuleAccessCodes => ExtractModuleCodes(EffectivePermissionCodes);

    public static IReadOnlyCollection<string> ExtractModuleCodes(IEnumerable<string> permissionCodes) =>
        permissionCodes
            .Where(c => c.StartsWith("module:", StringComparison.Ordinal))
            .Select(c => c["module:".Length..])
            .ToList();

    /// <summary>
    /// Base32 TOTP shared secret. Set as soon as setup begins, kept even if setup is abandoned —
    /// only <see cref="IsMfaEnabled"/> gates whether login actually requires a code. Stored in
    /// plaintext (no field-level encryption abstraction exists yet in this codebase); a real gap,
    /// not an oversight.
    /// </summary>
    public string? TotpSecret { get; private set; }

    public bool IsMfaEnabled { get; private set; }

    public DateTimeOffset? MfaEnabledAt { get; private set; }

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
        ContactInfo contactInfo)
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

        user.AddDomainEvent(new AppUserCreatedDomainEvent(user.Id));

        return user;
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    public void UpdateProfile(PersonName name, ContactInfo contactInfo)
    {
        Name = name;
        ContactInfo = contactInfo;
    }

    public void ChangePassword(string newPasswordHash)
    {
        if (string.IsNullOrWhiteSpace(newPasswordHash))
            throw new ArgumentException("Password hash is required.", nameof(newPasswordHash));

        PasswordHash = newPasswordHash;
    }

    public void AssignRole(Role role)
    {
        if (_roles.All(r => r.Id != role.Id))
            _roles.Add(role);
    }

    public void RemoveRole(Guid roleId) => _roles.RemoveAll(r => r.Id == roleId);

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

    public void BeginMfaSetup(string totpSecret)
    {
        if (string.IsNullOrWhiteSpace(totpSecret))
            throw new ArgumentException("TOTP secret is required.", nameof(totpSecret));

        TotpSecret = totpSecret;
    }

    public void EnableMfa()
    {
        if (string.IsNullOrWhiteSpace(TotpSecret))
            throw new InvalidOperationException("Cannot enable MFA before a TOTP secret has been set up.");

        IsMfaEnabled = true;
        MfaEnabledAt = DateTimeOffset.UtcNow;
    }

    public void DisableMfa()
    {
        IsMfaEnabled = false;
        MfaEnabledAt = null;
        TotpSecret = null;
    }
}
