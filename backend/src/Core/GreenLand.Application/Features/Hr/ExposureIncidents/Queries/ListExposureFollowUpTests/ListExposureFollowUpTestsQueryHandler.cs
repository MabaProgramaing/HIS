using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ExposureIncidents.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Queries.ListExposureFollowUpTests;

public sealed class ListExposureFollowUpTestsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListExposureFollowUpTestsQuery, Result<List<ExposureFollowUpTestDto>>>
{
    public async Task<Result<List<ExposureFollowUpTestDto>>> Handle(ListExposureFollowUpTestsQuery request, CancellationToken cancellationToken)
    {
        var items = await dbContext.ExposureFollowUpTests.AsNoTracking()
            .Where(t => t.ExposureIncidentId == request.ExposureIncidentId)
            .OrderBy(t => t.TestDate)
            .Select(t => new ExposureFollowUpTestDto(t.Id, t.ExposureIncidentId, t.TestType, t.TestDate, t.Result, t.Notes, t.RecordedAt, t.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
