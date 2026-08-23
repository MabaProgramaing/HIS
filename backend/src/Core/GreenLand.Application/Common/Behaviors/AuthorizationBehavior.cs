using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Common.Behaviors;

/// <summary>
/// Permission-based authorization checked inside the MediatR pipeline, not only via [Authorize] attributes.
/// A request that doesn't implement IRequirePermission passes through unchecked.
/// </summary>
public sealed class AuthorizationBehavior<TRequest, TResponse>(ICurrentUserService currentUser)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (request is not IRequirePermission requirement)
            return next(cancellationToken);

        if (!currentUser.IsAuthenticated)
        {
            return Task.FromResult(ResultFactory.CreateFailure<TResponse>(
                Error.Unauthorized("Auth.Unauthenticated", "Authentication is required.")));
        }

        if (!currentUser.HasPermission(requirement.PermissionCode))
        {
            return Task.FromResult(ResultFactory.CreateFailure<TResponse>(
                Error.Forbidden("Auth.Forbidden", $"Missing required permission '{requirement.PermissionCode}'.")));
        }

        return next(cancellationToken);
    }
}
