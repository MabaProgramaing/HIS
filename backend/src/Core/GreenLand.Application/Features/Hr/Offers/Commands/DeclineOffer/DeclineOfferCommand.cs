using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Offers.Commands.DeclineOffer;

public sealed record DeclineOfferCommand(Guid Id, string? Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:offers:write";
}
