using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Letters.DTOs;

namespace GreenLand.Application.Features.Hr.Letters.Queries.GetLetterTemplateById;

public sealed record GetLetterTemplateByIdQuery(Guid Id) : IQuery<Result<LetterTemplateDto>>, IRequirePermission
{
    public string PermissionCode => "hr:letters:read";
}
