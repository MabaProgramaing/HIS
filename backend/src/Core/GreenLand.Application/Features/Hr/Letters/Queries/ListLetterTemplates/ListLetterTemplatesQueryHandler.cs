using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Letters.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Letters.Queries.ListLetterTemplates;

public sealed class ListLetterTemplatesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListLetterTemplatesQuery, Result<PagedResult<LetterTemplateDto>>>
{
    public async Task<Result<PagedResult<LetterTemplateDto>>> Handle(ListLetterTemplatesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.LetterTemplates.AsNoTracking();

        if (request.LetterType is not null)
            query = query.Where(t => t.LetterType == request.LetterType);

        if (!request.IncludeInactive)
            query = query.Where(t => t.IsActive);

        query = query.OrderBy(t => t.Name).ThenBy(t => t.Id);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(t => new LetterTemplateDto(t.Id, t.Code, t.Name, t.LetterType.ToString(), t.BodyTemplate, t.IsActive, t.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<LetterTemplateDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
