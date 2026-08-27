using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.ImagingStudies.Commands.ChangeImagingStudyStatus;

public sealed class ChangeImagingStudyStatusCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<ChangeImagingStudyStatusCommand, Result>
{
    public async Task<Result> Handle(ChangeImagingStudyStatusCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ImagingStudy>();
        var study = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (study is null)
            return Result.Failure(Error.NotFound("ImagingStudy.NotFound", $"Imaging study '{request.Id}' was not found."));

        try
        {
            study.ChangeStatus(request.TargetStatus);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("ImagingStudy.InvalidStatus", ex.Message));
        }

        repository.Update(study);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
