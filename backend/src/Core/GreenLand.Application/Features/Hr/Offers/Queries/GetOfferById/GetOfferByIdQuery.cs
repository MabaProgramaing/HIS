using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Offers.DTOs;

namespace GreenLand.Application.Features.Hr.Offers.Queries.GetOfferById;

public sealed record GetOfferByIdQuery(Guid Id) : IQuery<Result<OfferDto>>, IRequirePermission
{
    public string PermissionCode => "hr:offers:read";
}
