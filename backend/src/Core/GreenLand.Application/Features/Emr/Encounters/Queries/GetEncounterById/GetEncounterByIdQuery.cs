using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Encounters.DTOs;

namespace GreenLand.Application.Features.Emr.Encounters.Queries.GetEncounterById;

public sealed record GetEncounterByIdQuery(Guid Id) : IQuery<Result<EncounterDto>>, IRequirePermission
{
    public string PermissionCode => "emr:encounters:read";
}
