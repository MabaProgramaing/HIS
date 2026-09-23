using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Common.Behaviors;

/// <summary>
/// Spec §31/§106 row-level report scoping: for any request implementing <see cref="IFacilityScopedReportQuery"/>,
/// overrides its FacilityId to the caller's own resolved facility whenever a restriction applies -- a plain
/// employee sees only their own facility's data regardless of what FacilityId they pass, while a caller
/// holding the cross-facility permission (or with no linked employee at all) is left untouched.
/// </summary>
public sealed class FacilityScopeBehavior<TRequest, TResponse>(ICurrentUserFacilityScopeResolver facilityScopeResolver)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (request is IFacilityScopedReportQuery scoped)
        {
            var restrictedFacilityId = await facilityScopeResolver.ResolveRestrictedFacilityIdAsync(
                scoped.CrossFacilityPermissionCode, cancellationToken);

            if (restrictedFacilityId is not null)
                scoped.FacilityId = restrictedFacilityId;
        }

        return await next(cancellationToken);
    }
}
