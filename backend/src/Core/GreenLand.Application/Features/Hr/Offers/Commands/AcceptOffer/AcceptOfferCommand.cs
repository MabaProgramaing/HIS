using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Offers.Commands.AcceptOffer;

public sealed record AcceptOfferCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:offers:write";
}
