using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.AnatomicalAnnotations.Commands.AddAnatomicalAnnotation;

public sealed class AddAnatomicalAnnotationCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<AddAnatomicalAnnotationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddAnatomicalAnnotationCommand request, CancellationToken cancellationToken)
    {
        var findingExists = await dbContext.AnatomicalFindings.AsNoTracking()
            .AnyAsync(f => f.Id == request.AnatomicalFindingId, cancellationToken);

        if (!findingExists)
            return Result.Failure<Guid>(Error.NotFound("AnatomicalFinding.NotFound", $"Anatomical finding '{request.AnatomicalFindingId}' was not found."));

        var annotation = AnatomicalAnnotation.Create(
            request.AnatomicalFindingId, request.BodyMapView, request.CoordinateX, request.CoordinateY, request.RegionId);

        var repository = unitOfWork.Repository<AnatomicalAnnotation>();
        await repository.AddAsync(annotation, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(annotation.Id);
    }
}
