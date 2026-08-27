using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.Referrals.Commands.CompleteReferral;

public sealed record CompleteReferralCommand(Guid Id, string Outcome) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:referrals:write";
}
