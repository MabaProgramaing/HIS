using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Encounters.DTOs;

namespace GreenLand.Application.Features.Emr.Encounters.Queries.GetOpenEncounterBoard;

public sealed record GetOpenEncounterBoardQuery : IQuery<Result<IReadOnlyList<OpenEncounterBoardItemDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:encounters:read";
}
