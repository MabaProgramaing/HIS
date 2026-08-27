using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.AnatomicalAnnotations.Commands.RemoveAnatomicalAnnotation;

public sealed class RemoveAnatomicalAnnotationCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<RemoveAnatomicalAnnotationCommand, Result>
{
    public async Task<Result> Handle(RemoveAnatomicalAnnotationCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<AnatomicalAnnotation>();

        var annotation = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (annotation is null)
            return Result.Failure(Error.NotFound("AnatomicalAnnotation.NotFound", $"Anatomical annotation '{request.Id}' was not found."));

        await repository.SoftDeleteAsync(request.Id, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
