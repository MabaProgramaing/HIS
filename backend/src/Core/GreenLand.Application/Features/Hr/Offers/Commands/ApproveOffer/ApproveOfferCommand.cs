using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Offers.Commands.ApproveOffer;

public sealed record ApproveOfferCommand(Guid Id, Guid ApprovedByEmployeeId)
    : ICommand<Result>, IRequirePermission, IRequireCallerAsApprover
{
    public string PermissionCode => "hr:offers:write";

    Guid IRequireCallerAsApprover.ApproverId => ApprovedByEmployeeId;
}
