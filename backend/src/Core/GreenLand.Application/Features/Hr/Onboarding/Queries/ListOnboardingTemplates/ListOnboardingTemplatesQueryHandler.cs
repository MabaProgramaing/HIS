using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Onboarding.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Onboarding.Queries.ListOnboardingTemplates;

public sealed class ListOnboardingTemplatesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListOnboardingTemplatesQuery, Result<PagedResult<OnboardingTemplateSummaryDto>>>
{
    public async Task<Result<PagedResult<OnboardingTemplateSummaryDto>>> Handle(
        ListOnboardingTemplatesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.OnboardingTemplates.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(t => t.IsActive);

        var joined =
            from t in query
            join j in dbContext.Jobs.AsNoTracking() on t.JobId equals j.Id into jobs
            from j in jobs.DefaultIfEmpty()
            join u in dbContext.OrgUnits.AsNoTracking() on t.OrgUnitId equals u.Id into orgUnits
            from u in orgUnits.DefaultIfEmpty()
            join f in dbContext.Facilities.AsNoTracking() on t.FacilityId equals f.Id into facilities
            from f in facilities.DefaultIfEmpty()
            orderby t.Name, t.Id
            select new { t, j, u, f };

        var totalCount = await joined.CountAsync(cancellationToken);

        var page = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        var templateIds = page.Select(x => x.t.Id).ToList();

        var taskCounts = await dbContext.OnboardingTemplateTasks.AsNoTracking()
            .Where(task => templateIds.Contains(task.TemplateId))
            .GroupBy(task => task.TemplateId)
            .Select(g => new { TemplateId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.TemplateId, g => g.Count, cancellationToken);

        var items = page.Select(x => new OnboardingTemplateSummaryDto(
            x.t.Id, x.t.Name, x.t.Description, x.t.JobId, x.j != null ? x.j.Name : null,
            x.t.EmployeeType == null ? null : x.t.EmployeeType.ToString(), x.t.OrgUnitId, x.u != null ? x.u.Name : null,
            x.t.FacilityId, x.f != null ? x.f.Name : null, x.t.IsActive,
            taskCounts.GetValueOrDefault(x.t.Id, 0), x.t.CreatedAt)).ToList();

        return Result.Success(new PagedResult<OnboardingTemplateSummaryDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
