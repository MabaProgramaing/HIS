using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkloadAssessments.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.WorkloadAssessments.Queries.GetWorkloadAssessmentById;

public sealed class GetWorkloadAssessmentByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetWorkloadAssessmentByIdQuery, Result<WorkloadAssessmentDto>>
{
    public async Task<Result<WorkloadAssessmentDto>> Handle(GetWorkloadAssessmentByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from w in dbContext.WorkloadAssessments.AsNoTracking()
            where w.Id == request.Id
            join u in dbContext.OrgUnits.AsNoTracking() on w.OrgUnitId equals u.Id
            select new WorkloadAssessmentDto(
                w.Id, w.OrgUnitId, u.Name, w.PeriodStart, w.PeriodEnd, w.PatientVolume, w.BedOccupancy, w.Admissions,
                w.ErVisits, w.Surgeries, w.Procedures, w.LabTests, w.ImagingStudies, w.NursingHours,
                w.PatientAcuityScore, w.ServiceDemandIndex, w.Notes, w.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<WorkloadAssessmentDto>(Error.NotFound("WorkloadAssessment.NotFound", $"Workload assessment '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
