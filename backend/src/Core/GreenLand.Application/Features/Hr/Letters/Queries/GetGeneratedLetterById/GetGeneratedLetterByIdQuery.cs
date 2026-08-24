using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Letters.DTOs;

namespace GreenLand.Application.Features.Hr.Letters.Queries.GetGeneratedLetterById;

public sealed record GetGeneratedLetterByIdQuery(Guid Id) : IQuery<Result<GeneratedLetterDto>>, IRequirePermission
{
    public string PermissionCode => "hr:letters:read";
}
