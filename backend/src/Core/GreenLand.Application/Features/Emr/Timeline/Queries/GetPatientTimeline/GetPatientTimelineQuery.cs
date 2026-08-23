using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Timeline.DTOs;

namespace GreenLand.Application.Features.Emr.Timeline.Queries.GetPatientTimeline;

public sealed record GetPatientTimelineQuery(
    Guid PatientId,
    DateTimeOffset? FromDate,
    DateTimeOffset? ToDate,
    string? EventType,
    Guid? AfterId,
    int PageSize = 20) : IQuery<Result<CursorPagedResult<ClinicalTimelineEventDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:timeline:read";
}
