using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Letters.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Letters.Queries.ListGeneratedLetters;

public sealed class ListGeneratedLettersQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListGeneratedLettersQuery, Result<PagedResult<GeneratedLetterDto>>>
{
    public async Task<Result<PagedResult<GeneratedLetterDto>>> Handle(ListGeneratedLettersQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.GeneratedLetters.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(l => l.EmployeeId == request.EmployeeId);

        var joined =
            from l in query
            join t in dbContext.LetterTemplates.AsNoTracking() on l.TemplateId equals t.Id
            join e in dbContext.Employees.AsNoTracking() on l.EmployeeId equals e.Id
            orderby l.CreatedAt descending, l.Id
            select new { l, t, e };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new GeneratedLetterDto(
                x.l.Id, x.l.LetterNumber, x.l.TemplateId, x.t.Name, x.t.LetterType.ToString(), x.l.EmployeeId,
                x.e.Name.MiddleName == null ? x.e.Name.FirstName + " " + x.e.Name.LastName : x.e.Name.FirstName + " " + x.e.Name.MiddleName + " " + x.e.Name.LastName,
                x.e.EmployeeNumber, x.l.RenderedContent, x.l.GeneratedBy, x.l.SignedBy, x.l.SignedAt, x.l.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<GeneratedLetterDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
