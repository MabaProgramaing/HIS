using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Letters.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Letters.Queries.ListLetterTemplates;

public sealed record ListLetterTemplatesQuery(
    LetterType? LetterType = null,
    bool IncludeInactive = false,
    int PageNumber = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<LetterTemplateDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:letters:read";
}
