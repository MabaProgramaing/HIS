using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.Referrals.Commands.AcceptReferral;

public sealed record AcceptReferralCommand(Guid Id, Guid? ReceivingProviderId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:referrals:write";
}
