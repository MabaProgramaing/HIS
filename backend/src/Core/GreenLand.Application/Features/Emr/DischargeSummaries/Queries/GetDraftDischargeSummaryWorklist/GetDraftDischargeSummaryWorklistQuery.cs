using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.DischargeSummaries.DTOs;

namespace GreenLand.Application.Features.Emr.DischargeSummaries.Queries.GetDraftDischargeSummaryWorklist;

public sealed record GetDraftDischargeSummaryWorklistQuery
    : IQuery<Result<IReadOnlyList<DraftDischargeSummaryWorklistItemDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:discharge:read";
}
