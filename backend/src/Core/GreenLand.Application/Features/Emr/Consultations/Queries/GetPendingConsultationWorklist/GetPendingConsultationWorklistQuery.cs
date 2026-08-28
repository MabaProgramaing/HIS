using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Consultations.DTOs;

namespace GreenLand.Application.Features.Emr.Consultations.Queries.GetPendingConsultationWorklist;

public sealed record GetPendingConsultationWorklistQuery
    : IQuery<Result<IReadOnlyList<PendingConsultationWorklistItemDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:consultations:read";
}
