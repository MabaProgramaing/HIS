using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.CarePlans.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.CarePlans.Queries.ListCarePlansForPatient;

/// <summary>
/// Orders/filters at the DB level by CreatedAt (DateTimeOffset) -- correct for Postgres, not
/// unit-testable under the SQLite fixture (see PROGRESS.md "Known Test Infrastructure Gap").
/// </summary>
public sealed class ListCarePlansForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCarePlansForPatientQuery, Result<CursorPagedResult<CarePlanDto>>>
{
    public async Task<Result<CursorPagedResult<CarePlanDto>>> Handle(ListCarePlansForPatientQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.CarePlans.AsNoTracking().Where(c => c.PatientId == request.PatientId);

        if (request.Status is not null)
            query = query.Where(c => c.Status == request.Status);

        if (request.AfterId is not null)
        {
            var afterPlan = await dbContext.CarePlans.AsNoTracking()
                .Where(c => c.Id == request.AfterId)
                .Select(c => new { c.CreatedAt, c.Id })
                .FirstOrDefaultAsync(cancellationToken);

            if (afterPlan is not null)
            {
                query = query.Where(c => c.CreatedAt < afterPlan.CreatedAt
                    || (c.CreatedAt == afterPlan.CreatedAt && c.Id.CompareTo(afterPlan.Id) > 0));
            }
        }

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var carePlans = await query
            .OrderByDescending(c => c.CreatedAt).ThenBy(c => c.Id)
            .Take(pageSize + 1)
            .Select(c => new CarePlanDto(
                c.Id, c.PatientId, c.EncounterId, c.ProblemDescription, c.Goal, c.Target, c.Intervention, c.ResponsiblePersonId,
                c.ResponsibleTeam,
                c.ResponsibleTeamItemId,
                dbContext.ClinicalCatalogItems.Where(item => item.Id == c.ResponsibleTeamItemId)
                    .Select(item => item.NameEn).FirstOrDefault(),
                c.PlannedDate, c.ReviewDate, c.Progress, c.Outcome, c.Status.ToString(), c.CreatedByUserId))
            .ToListAsync(cancellationToken);

        var hasMore = carePlans.Count > pageSize;
        var pageItems = await CarePlanOutcomeTarget.WithProgressAsync(
            dbContext, hasMore ? carePlans.Take(pageSize).ToList() : carePlans, cancellationToken);
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<CarePlanDto>(pageItems, nextCursor));
    }
}
