using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Letters.DTOs;
using GreenLand.Application.Features.Hr.Letters.Queries.ListGeneratedLetters;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Letters;

public sealed record EssListMyLettersQuery(int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<GeneratedLetterDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssListMyLettersQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<EssListMyLettersQuery, Result<PagedResult<GeneratedLetterDto>>>
{
    public async Task<Result<PagedResult<GeneratedLetterDto>>> Handle(EssListMyLettersQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<PagedResult<GeneratedLetterDto>>(employeeResult.FirstError);

        var query = new ListGeneratedLettersQuery(employeeResult.Value.Id, Math.Max(1, request.PageNumber), Math.Clamp(request.PageSize, 1, 100));

        return await new ListGeneratedLettersQueryHandler(dbContext).Handle(query, cancellationToken);
    }
}
