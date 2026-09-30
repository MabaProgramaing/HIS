using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Projects.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Projects.Queries.ListProjects;

public sealed class ListProjectsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListProjectsQuery, Result<IReadOnlyList<ProjectDto>>>
{
    public async Task<Result<IReadOnlyList<ProjectDto>>> Handle(ListProjectsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Projects.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(x => x.IsActive);

        var items = await query
            .OrderBy(x => x.Code)
            .Select(x => new ProjectDto(x.Id, x.Code, x.Name, x.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<ProjectDto>>(items);
    }
}
