using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Onboarding.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Onboarding.Queries.ListOnboardingInstances;

public sealed class ListOnboardingInstancesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListOnboardingInstancesQuery, Result<PagedResult<OnboardingInstanceSummaryDto>>>
{
    public async Task<Result<PagedResult<OnboardingInstanceSummaryDto>>> Handle(
        ListOnboardingInstancesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.OnboardingInstances.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(i => i.EmployeeId == request.EmployeeId);

        if (request.Status is not null)
            query = query.Where(i => i.Status == request.Status);

        var joined =
            from i in query
            join e in dbContext.Employees.AsNoTracking() on i.EmployeeId equals e.Id
            join t in dbContext.OnboardingTemplates.AsNoTracking() on i.TemplateId equals t.Id
            orderby i.CreatedAt descending, i.Id
            select new { i, e, t };

        var totalCount = await joined.CountAsync(cancellationToken);

        var page = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new
            {
                x.i.Id,
                x.i.EmployeeId,
                EmployeeName = x.e.Name.MiddleName == null ? x.e.Name.FirstName + " " + x.e.Name.LastName : x.e.Name.FirstName + " " + x.e.Name.MiddleName + " " + x.e.Name.LastName,
                x.e.EmployeeNumber,
                x.i.TemplateId,
                TemplateName = x.t.Name,
                x.i.StartedOn,
                x.i.Status,
                x.i.CompletedAt,
                x.i.CreatedAt
            })
            .ToListAsync(cancellationToken);

        var instanceIds = page.Select(x => x.Id).ToList();

        var taskCounts = await dbContext.OnboardingTaskInstances.AsNoTracking()
            .Where(t => instanceIds.Contains(t.InstanceId))
            .GroupBy(t => t.InstanceId)
            .Select(g => new
            {
                InstanceId = g.Key,
                Total = g.Count(),
                Completed = g.Count(t => t.Status == OnboardingTaskStatus.Completed || t.Status == OnboardingTaskStatus.Skipped)
            })
            .ToDictionaryAsync(g => g.InstanceId, cancellationToken);

        var items = page.Select(x =>
        {
            var counts = taskCounts.GetValueOrDefault(x.Id);

            return new OnboardingInstanceSummaryDto(
                x.Id, x.EmployeeId, x.EmployeeName, x.EmployeeNumber, x.TemplateId, x.TemplateName, x.StartedOn,
                x.Status.ToString(), x.CompletedAt, counts?.Total ?? 0, counts?.Completed ?? 0, x.CreatedAt);
        }).ToList();

        return Result.Success(new PagedResult<OnboardingInstanceSummaryDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
