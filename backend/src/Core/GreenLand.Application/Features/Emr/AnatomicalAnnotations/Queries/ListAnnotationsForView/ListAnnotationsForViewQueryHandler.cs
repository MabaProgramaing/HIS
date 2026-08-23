using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.AnatomicalAnnotations.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.AnatomicalAnnotations.Queries.ListAnnotationsForView;

public sealed class ListAnnotationsForViewQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListAnnotationsForViewQuery, Result<IReadOnlyList<AnatomicalAnnotationDto>>>
{
    public async Task<Result<IReadOnlyList<AnatomicalAnnotationDto>>> Handle(ListAnnotationsForViewQuery request, CancellationToken cancellationToken)
    {
        var annotations = await dbContext.AnatomicalAnnotations.AsNoTracking()
            .Where(a => a.BodyMapView == request.BodyMapView)
            .Join(dbContext.AnatomicalFindings.AsNoTracking().Where(f => f.PatientId == request.PatientId),
                a => a.AnatomicalFindingId, f => f.Id, (a, f) => new AnatomicalAnnotationDto(
                    a.Id, a.AnatomicalFindingId, a.BodyMapView.ToString(), a.CoordinateX, a.CoordinateY, a.RegionId))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<AnatomicalAnnotationDto>>(annotations);
    }
}
