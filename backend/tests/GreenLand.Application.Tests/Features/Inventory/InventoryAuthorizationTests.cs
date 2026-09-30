using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Items.Commands.CreateItem;
using GreenLand.Application.Features.Inventory.Items.Queries.GetItemById;
using MediatR;

namespace GreenLand.Application.Tests.Features.Inventory;

/// <summary>
/// Inventory commands and queries carry IRequirePermission like every EMR/HR request, so the
/// pipeline's AuthorizationBehavior gates them. Before this, the inventory feature implemented no
/// IRequirePermission at all, so any authenticated user could read or mutate stock regardless of
/// role. These tests pin the permission codes and the allow/deny behavior.
/// </summary>
public sealed class InventoryAuthorizationTests
{
    private sealed class StubCurrentUser(bool authenticated, params string[] permissions) : ICurrentUserService
    {
        private readonly HashSet<string> _permissions = [.. permissions];

        public Guid? UserId => authenticated ? Guid.NewGuid() : null;
        public Guid? SessionId => null;
        public string? IpAddress => null;
        public string? Username => "test-user";
        public bool IsAuthenticated => authenticated;
        public IReadOnlyCollection<string> Permissions => _permissions;
        public bool HasPermission(string permissionCode) => _permissions.Contains(permissionCode);
    }

    private static readonly RequestHandlerDelegate<Result<Guid>> Next =
        _ => Task.FromResult(Result.Success(Guid.NewGuid()));

    [Fact]
    public void CreateItemCommand_RequiresWritePermission()
    {
        var command = new CreateItemCommand("C", "N", Guid.NewGuid(), Guid.NewGuid(), null, null, false, false, null, null);
        Assert.Equal("inventory:items:write", ((IRequirePermission)command).PermissionCode);
    }

    [Fact]
    public void GetItemByIdQuery_RequiresReadPermission()
    {
        var query = new GetItemByIdQuery(Guid.NewGuid());
        Assert.Equal("inventory:items:read", ((IRequirePermission)query).PermissionCode);
    }

    [Fact]
    public async Task Authorization_WithoutPermission_IsForbidden()
    {
        var behavior = new AuthorizationBehavior<CreateItemCommand, Result<Guid>>(
            new StubCurrentUser(authenticated: true));

        var command = new CreateItemCommand("C", "N", Guid.NewGuid(), Guid.NewGuid(), null, null, false, false, null, null);
        var result = await behavior.Handle(command, Next, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("Auth.Forbidden", result.FirstError.Code);
    }

    [Fact]
    public async Task Authorization_WithPermission_PassesThrough()
    {
        var behavior = new AuthorizationBehavior<CreateItemCommand, Result<Guid>>(
            new StubCurrentUser(authenticated: true, "inventory:items:write"));

        var command = new CreateItemCommand("C", "N", Guid.NewGuid(), Guid.NewGuid(), null, null, false, false, null, null);
        var result = await behavior.Handle(command, Next, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Authorization_Unauthenticated_IsUnauthorized()
    {
        var behavior = new AuthorizationBehavior<CreateItemCommand, Result<Guid>>(
            new StubCurrentUser(authenticated: false));

        var command = new CreateItemCommand("C", "N", Guid.NewGuid(), Guid.NewGuid(), null, null, false, false, null, null);
        var result = await behavior.Handle(command, Next, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("Auth.Unauthenticated", result.FirstError.Code);
    }
}
