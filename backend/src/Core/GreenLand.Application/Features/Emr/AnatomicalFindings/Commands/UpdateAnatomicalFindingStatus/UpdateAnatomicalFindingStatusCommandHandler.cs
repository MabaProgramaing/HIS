using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.AnatomicalFindings.Commands.UpdateAnatomicalFindingStatus;

public sealed class UpdateAnatomicalFindingStatusCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateAnatomicalFindingStatusCommand, Result>
{
    public async Task<Result> Handle(UpdateAnatomicalFindingStatusCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<AnatomicalFinding>();

        var finding = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (finding is null)
            return Result.Failure(Error.NotFound("AnatomicalFinding.NotFound", $"Anatomical finding '{request.Id}' was not found."));

        try
        {
            finding.ChangeStatus(request.Status, request.ResolutionDate);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("AnatomicalFinding.InvalidStatusChange", ex.Message));
        }

        repository.Update(finding);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
