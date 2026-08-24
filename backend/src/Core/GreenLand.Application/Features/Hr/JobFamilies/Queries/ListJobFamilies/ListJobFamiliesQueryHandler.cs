using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.JobFamilies.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.JobFamilies.Queries.ListJobFamilies;

public sealed class ListJobFamiliesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListJobFamiliesQuery, Result<IReadOnlyList<JobFamilyDto>>>
{
    public async Task<Result<IReadOnlyList<JobFamilyDto>>> Handle(ListJobFamiliesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.JobFamilies.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(f => f.IsActive);

        var jobFamilies = await query
            .OrderBy(f => f.Name)
            .Select(f => new JobFamilyDto(f.Id, f.Code, f.Name, f.ArabicName, f.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<JobFamilyDto>>(jobFamilies);
    }
}
