using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.OccupationalHealth.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.OccupationalHealth.Queries.GetOccupationalHealthAssessmentById;

public sealed class GetOccupationalHealthAssessmentByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetOccupationalHealthAssessmentByIdQuery, Result<OccupationalHealthAssessmentDto>>
{
    public async Task<Result<OccupationalHealthAssessmentDto>> Handle(GetOccupationalHealthAssessmentByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from a in dbContext.OccupationalHealthAssessments.AsNoTracking()
            where a.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on a.EmployeeId equals e.Id
            select new OccupationalHealthAssessmentDto(
                a.Id, a.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, e.EmployeeNumber, a.AssessmentType.ToString(),
                a.ScheduledDate, a.Notes, a.Status.ToString(), a.ConductedBy, a.FitnessStatus == null ? null : a.FitnessStatus.ToString(),
                a.RestrictionDetails, a.RestrictionStartDate, a.RestrictionEndDate, a.NextAssessmentDueDate,
                a.CompletedAt, a.CancelledAt, a.CancellationReason, a.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        if (dto is null)
            return Result.Failure<OccupationalHealthAssessmentDto>(Error.NotFound("OccupationalHealthAssessment.NotFound", $"Assessment '{request.Id}' was not found."));

        return Result.Success(dto);
    }
}
