using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Surveys.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Surveys.Queries.ListSurveys;

public sealed class ListSurveysQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSurveysQuery, Result<PagedResult<SurveyDto>>>
{
    public async Task<Result<PagedResult<SurveyDto>>> Handle(ListSurveysQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Surveys.AsNoTracking();

        if (request.SurveyType is not null)
            query = query.Where(s => s.SurveyType == request.SurveyType);

        if (request.Status is not null)
            query = query.Where(s => s.Status == request.Status);

        query = query.OrderByDescending(s => s.CreatedAt).ThenBy(s => s.Id);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(s => new SurveyDto(s.Id, s.Title, s.SurveyType.ToString(), s.IsAnonymous, s.Status.ToString(), s.OpensAt, s.ClosesAt, s.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<SurveyDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
