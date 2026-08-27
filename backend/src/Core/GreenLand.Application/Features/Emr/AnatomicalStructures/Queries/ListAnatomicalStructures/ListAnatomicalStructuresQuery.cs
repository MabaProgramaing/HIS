using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.AnatomicalStructures.DTOs;

namespace GreenLand.Application.Features.Emr.AnatomicalStructures.Queries.ListAnatomicalStructures;

/// <summary>Reference-data read — rides on emr:anatomical-findings:read, no separate permission for a seeded catalog.</summary>
public sealed record ListAnatomicalStructuresQuery : IQuery<Result<IReadOnlyList<AnatomicalStructureDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:anatomical-findings:read";
}
