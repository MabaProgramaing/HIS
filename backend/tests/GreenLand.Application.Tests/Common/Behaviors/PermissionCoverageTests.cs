using GreenLand.Application.Common.Messaging;
using MediatR;

namespace GreenLand.Application.Tests.Common.Behaviors;

/// <summary>
/// Assembly-wide regression guard for <see cref="Common.Behaviors.AuthorizationBehavior{TRequest,TResponse}"/>,
/// which waves through any request that does not implement <see cref="IRequirePermission"/>. Missing the
/// marker is therefore silent: the endpoint keeps working, for everyone. That has already happened twice --
/// the whole inventory feature shipped with no permission markers at all, and
/// <c>GetPatientChartContextQuery</c> exposed any patient's encounter, bed, allergies and safety counts to
/// every signed-in user. <c>InventoryListFacilityScopeTests</c> guarded inventory alone; this covers the
/// assembly, so the next module cannot repeat it.
///
/// A request is permissioned, <see cref="ISystemDispatchedRequest"/> (no caller to check) or
/// <see cref="ISelfScopedRequest"/> (acts only on the caller's own row, or runs before sign-in). Anything
/// else fails here rather than in production.
/// </summary>
public sealed class PermissionCoverageTests
{
    [Fact]
    public void EveryApplicationRequest_DeclaresHowItIsAuthorized()
    {
        var unguarded = ApplicationRequests()
            .Where(t => !typeof(IRequirePermission).IsAssignableFrom(t))
            .Where(t => !typeof(ISystemDispatchedRequest).IsAssignableFrom(t))
            .Where(t => !typeof(ISelfScopedRequest).IsAssignableFrom(t))
            .Select(t => t.FullName)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();

        Assert.True(unguarded.Count == 0,
            "These MediatR requests carry no IRequirePermission, so AuthorizationBehavior lets every " +
            "authenticated user execute them. Add the permission code, or declare ISystemDispatchedRequest " +
            "/ ISelfScopedRequest if that is genuinely what they are: " + string.Join(", ", unguarded));
    }

    [Fact]
    public void NoRequestDeclaresTwoConflictingAuthorizationModes()
    {
        // The three markers answer the same question. A request carrying two of them means one of the
        // answers is wrong, and the guard above would accept it on the strength of the weaker one.
        var conflicting = ApplicationRequests()
            .Where(t => new[]
            {
                typeof(IRequirePermission).IsAssignableFrom(t),
                typeof(ISystemDispatchedRequest).IsAssignableFrom(t),
                typeof(ISelfScopedRequest).IsAssignableFrom(t),
            }.Count(declared => declared) > 1)
            .Select(t => t.FullName)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();

        Assert.True(conflicting.Count == 0,
            "These requests declare more than one authorization mode: " + string.Join(", ", conflicting));
    }

    /// <summary>Every concrete MediatR request in the Application assembly -- commands and queries alike.</summary>
    private static List<Type> ApplicationRequests() =>
        typeof(IRequirePermission).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .Where(t => t.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>)))
            .ToList();
}
