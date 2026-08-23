using GreenLand.Application.Common.Interfaces;

namespace GreenLand.Application.Tests.TestDoubles;

public sealed class FakeCurrentUserService : ICurrentUserService
{
    public Guid? UserId { get; set; }

    public Guid? SessionId { get; set; }

    public string? Username => "test-user";

    public bool IsAuthenticated => true;

    public IReadOnlyCollection<string> Permissions => [];

    public bool HasPermission(string permissionCode) => true;
}
