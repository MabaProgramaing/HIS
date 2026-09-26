using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkloadAssessments.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.WorkloadAssessments.Queries.ListWorkloadAssessments;

public sealed class ListWorkloadAssessmentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListWorkloadAssessmentsQuery, Result<PagedResult<WorkloadAssessmentDto>>>
{
    public async Task<Result<PagedResult<WorkloadAssessmentDto>>> Handle(
        ListWorkloadAssessmentsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.WorkloadAssessments.AsNoTracking();

        if (request.OrgUnitId is not null)
            query = query.Where(w => w.OrgUnitId == request.OrgUnitId);

        if (request.PeriodStart is not null)
            query = query.Where(w => w.PeriodEnd >= request.PeriodStart);

        if (request.PeriodEnd is not null)
            query = query.Where(w => w.PeriodStart <= request.PeriodEnd);

        var joined =
            from w in query
            join u in dbContext.OrgUnits.AsNoTracking() on w.OrgUnitId equals u.Id
            orderby w.PeriodStart descending, w.Id
            select new WorkloadAssessmentDto(
                w.Id, w.OrgUnitId, u.Name, w.PeriodStart, w.PeriodEnd, w.PatientVolume, w.BedOccupancy, w.Admissions,
                w.ErVisits, w.Surgeries, w.Procedures, w.LabTests, w.ImagingStudies, w.NursingHours,
                w.PatientAcuityScore, w.ServiceDemandIndex, w.Notes, w.CreatedAt);

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<WorkloadAssessmentDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
