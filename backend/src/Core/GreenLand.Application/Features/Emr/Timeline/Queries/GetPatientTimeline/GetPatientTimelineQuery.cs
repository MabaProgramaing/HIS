using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Timeline.DTOs;

namespace GreenLand.Application.Features.Emr.Timeline.Queries.GetPatientTimeline;

/// <param name="EventTypePrefix">
/// Matches a whole category of events by their dotted prefix (e.g. "emr.medication."), so the
/// timeline can be filtered to "medications" rather than one exact event type (spec §11).
/// </param>
public sealed record GetPatientTimelineQuery(
    Guid PatientId,
    DateTimeOffset? FromDate,
    DateTimeOffset? ToDate,
    string? EventType,
    string? EventTypePrefix,
    Guid? AfterId,
    int PageSize = 20) : IQuery<Result<CursorPagedResult<ClinicalTimelineEventDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:timeline:read";
}
