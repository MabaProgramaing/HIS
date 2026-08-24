using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.JobGrades.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.JobGrades.Queries.ListJobGrades;

public sealed class ListJobGradesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListJobGradesQuery, Result<IReadOnlyList<JobGradeDto>>>
{
    public async Task<Result<IReadOnlyList<JobGradeDto>>> Handle(ListJobGradesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.JobGrades.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(g => g.IsActive);

        var jobGrades = await query
            .OrderBy(g => g.Level)
            .Select(g => new JobGradeDto(g.Id, g.Code, g.Name, g.ArabicName, g.Level, g.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<JobGradeDto>>(jobGrades);
    }
}
