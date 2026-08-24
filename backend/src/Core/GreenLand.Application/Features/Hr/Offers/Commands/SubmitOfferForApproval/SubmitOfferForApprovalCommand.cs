using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Offers.Commands.SubmitOfferForApproval;

public sealed record SubmitOfferForApprovalCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:offers:write";
}
