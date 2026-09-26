using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using MediatR;

namespace GreenLand.Application.Common.Behaviors;

/// <summary>
/// Fills a blank <c>FacilityId</c> on any inventory facility-scoped query from the request's
/// <c>facilityId</c> parameter (see <see cref="IRequestedFacilityAccessor"/>), so a facility chosen
/// once in the shell reaches every list and report without each controller binding it. Runs ahead
/// of <see cref="FacilityScopeBehavior{TRequest,TResponse}"/>, which still forces a restricted
/// caller's own facility over whatever was asked for -- this widens nothing.
/// </summary>
public sealed class RequestedFacilityBehavior<TRequest, TResponse>(IRequestedFacilityAccessor requestedFacility)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (request is IInventoryFacilityScopedQuery { FacilityId: null } scoped
            && requestedFacility.RequestedFacilityId is { } facilityId)
        {
            scoped.FacilityId = facilityId;
        }

        return next(cancellationToken);
    }
}
