using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Referrals.DTOs;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Referrals.Queries.ListReferralsForPatient;

public sealed record ListReferralsForPatientQuery(Guid PatientId, ReferralStatus? Status, Guid? AfterId, int PageSize = 20)
    : IQuery<Result<CursorPagedResult<ReferralDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:referrals:read";
}
