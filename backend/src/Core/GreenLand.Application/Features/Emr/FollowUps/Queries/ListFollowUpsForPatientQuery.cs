using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.FollowUps.DTOs;

namespace GreenLand.Application.Features.Emr.FollowUps.Queries;

public sealed record ListFollowUpsForPatientQuery(Guid PatientId)
    : IQuery<Result<IReadOnlyList<FollowUpDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:follow-ups:read";
}
