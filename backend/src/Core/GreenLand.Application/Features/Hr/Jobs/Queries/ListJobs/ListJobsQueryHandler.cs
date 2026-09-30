using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Jobs.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Jobs.Queries.ListJobs;

public sealed class ListJobsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListJobsQuery, Result<PagedResult<JobDto>>>
{
    public async Task<Result<PagedResult<JobDto>>> Handle(ListJobsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Jobs.AsNoTracking();

        if (request.JobFamilyId is not null)
            query = query.Where(j => j.JobFamilyId == request.JobFamilyId);

        if (!request.IncludeInactive)
            query = query.Where(j => j.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(j => j.Code.Contains(search) || j.Name.Contains(search));
        }

        // OrderBy runs on the raw entity/join before the DTO projection -- see the 2026-08-24 HR
        // progress notes on why an ORDER BY after a DTO-record Select fails to translate in EF Core.
        var projected =
            from j in query
            join f in dbContext.JobFamilies.AsNoTracking() on j.JobFamilyId equals f.Id
            join g in dbContext.JobGrades.AsNoTracking() on j.JobGradeId equals g.Id into grades
            from g in grades.DefaultIfEmpty()
            orderby j.Name, j.Id
            select new JobDto(
                j.Id, j.Code, j.Name, j.ArabicName, j.JobFamilyId, f.Name, j.JobGradeId, g != null ? g.Name : null,
                j.JobFunction, j.JobCategory, j.JobLevel, j.CareerLevel, j.Description, j.Responsibilities,
                j.RequiredQualifications, j.RequiredEducation, j.MinimumExperienceYears, j.RequiredSkills,
                j.WorkingConditions, j.PhysicalRequirements, j.RiskClassification.ToString(), j.IsActive, j.CreatedAt);

        var totalCount = await projected.CountAsync(cancellationToken);

        var items = await projected
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<JobDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
