using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Offers.Commands.SendOffer;

public sealed record SendOfferCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:offers:write";
}
