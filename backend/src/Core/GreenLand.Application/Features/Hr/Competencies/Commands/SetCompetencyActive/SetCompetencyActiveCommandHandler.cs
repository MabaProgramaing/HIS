using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Competencies.Commands.SetCompetencyActive;

public sealed class SetCompetencyActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetCompetencyActiveCommand, Result>
{
    public async Task<Result> Handle(SetCompetencyActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Competency>();
        var competency = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (competency is null)
            return Result.Failure(Error.NotFound("Competency.NotFound", $"Competency '{request.Id}' was not found."));

        if (request.IsActive)
            competency.Activate();
        else
            competency.Deactivate();

        repository.Update(competency);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
