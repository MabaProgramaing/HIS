using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.LaboratoryResults.DTOs;

namespace GreenLand.Application.Features.Emr.LaboratoryResults.Queries.GetCriticalLabWorklist;

public sealed record GetCriticalLabWorklistQuery : IQuery<Result<IReadOnlyList<CriticalLabWorklistItemDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:lab-results:read";
}
