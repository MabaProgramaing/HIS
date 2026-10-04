using GreenLand.Application.Common.Interfaces;

namespace GreenLand.Application.Tests.TestDoubles;

public sealed class FakeCurrentUserService : ICurrentUserService
{
    public Guid? UserId { get; set; }

    public Guid? SessionId { get; set; }

    public string? Username => "test-user";

    public bool IsAuthenticated { get; set; } = true;

    public IReadOnlyCollection<string> Permissions => [];

    /// <summary>Null by default, which is what a caller outside an HTTP request looks like (HIS-153);
    /// a test exercising audit provenance sets it.</summary>
    public string? IpAddress { get; set; }

    /// <summary>Tests that don't care about authorization leave this null, so <see cref="HasPermission"/>
    /// keeps its old "always succeeds" default; a test exercising a permission-gated code path (e.g. PII
    /// masking) sets this to scope the fake caller down to exactly the permissions it should hold.</summary>
    public HashSet<string>? GrantedPermissions { get; set; }

    public bool HasPermission(string permissionCode) => GrantedPermissions is null || GrantedPermissions.Contains(permissionCode);
}
