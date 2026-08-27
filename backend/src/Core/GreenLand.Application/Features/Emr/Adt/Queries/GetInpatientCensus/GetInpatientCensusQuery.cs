using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Adt.DTOs;

namespace GreenLand.Application.Features.Emr.Adt.Queries.GetInpatientCensus;

public sealed record GetInpatientCensusQuery(Guid? WardId)
    : IQuery<Result<IReadOnlyList<InpatientCensusItemDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:adt:read";
}
