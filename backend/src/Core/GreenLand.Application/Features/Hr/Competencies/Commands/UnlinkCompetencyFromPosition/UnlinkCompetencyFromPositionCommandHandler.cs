using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Competencies.Commands.UnlinkCompetencyFromPosition;

public sealed class UnlinkCompetencyFromPositionCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UnlinkCompetencyFromPositionCommand, Result>
{
    public async Task<Result> Handle(UnlinkCompetencyFromPositionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PositionCompetency>();
        var link = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (link is null)
            return Result.Failure(Error.NotFound("PositionCompetency.NotFound", $"Link '{request.Id}' was not found."));

        await repository.SoftDeleteAsync(request.Id, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
