using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Letters.DTOs;

namespace GreenLand.Application.Features.Hr.Letters.Queries.ListGeneratedLetters;

public sealed record ListGeneratedLettersQuery(Guid? EmployeeId = null, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<GeneratedLetterDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:letters:read";
}
