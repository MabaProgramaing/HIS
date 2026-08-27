using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.Referrals.Commands.DeclineReferral;

public sealed record DeclineReferralCommand(Guid Id, string Reason, Guid? ReasonItemId = null) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:referrals:write";
}
