using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.AnatomicalFindings.DTOs;

namespace GreenLand.Application.Features.Emr.AnatomicalFindings.Queries.GetAnatomicalFindingById;

public sealed record GetAnatomicalFindingByIdQuery(Guid Id) : IQuery<Result<AnatomicalFindingDto>>, IRequirePermission
{
    public string PermissionCode => "emr:anatomical-findings:read";
}
