using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Offers.DTOs;

namespace GreenLand.Application.Features.Hr.Offers.Queries.ListOffersByApplication;

public sealed record ListOffersByApplicationQuery(Guid ApplicationId) : IQuery<Result<List<OfferDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:offers:read";
}
