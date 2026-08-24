using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.Referrals.Commands.CancelReferral;

public sealed record CancelReferralCommand(Guid Id, string Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:referrals:write";
}
