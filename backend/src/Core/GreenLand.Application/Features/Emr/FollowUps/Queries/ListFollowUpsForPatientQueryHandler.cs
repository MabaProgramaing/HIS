using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.FollowUps.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.FollowUps.Queries;

public sealed class ListFollowUpsForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListFollowUpsForPatientQuery, Result<IReadOnlyList<FollowUpDto>>>
{
    public async Task<Result<IReadOnlyList<FollowUpDto>>> Handle(ListFollowUpsForPatientQuery request, CancellationToken cancellationToken)
    {
        var followUps = await dbContext.FollowUps.AsNoTracking()
            .Where(f => f.PatientId == request.PatientId)
            .OrderByDescending(f => f.RecommendedDate)
            .Select(f => new FollowUpDto(
                f.Id, f.PatientId, f.EncounterId, f.SpecialtyItemId, f.Specialty, f.RecommendedDate,
                f.ResponsibleProviderId, f.Reason, f.Instructions, f.AppointmentReference,
                f.Status.ToString(), f.CompletedAt))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<FollowUpDto>>(followUps);
    }
}
