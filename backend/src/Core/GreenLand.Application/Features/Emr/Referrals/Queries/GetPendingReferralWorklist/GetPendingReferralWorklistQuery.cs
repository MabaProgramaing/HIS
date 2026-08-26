using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Referrals.DTOs;

namespace GreenLand.Application.Features.Emr.Referrals.Queries.GetPendingReferralWorklist;

public sealed record GetPendingReferralWorklistQuery : IQuery<Result<IReadOnlyList<PendingReferralWorklistItemDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:referrals:read";
}
