using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.Encounters.Commands.CancelEncounter;

public sealed class CancelEncounterCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CancelEncounterCommand, Result>
{
    public async Task<Result> Handle(CancelEncounterCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Encounter>();

        var encounter = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (encounter is null)
            return Result.Failure(Error.NotFound("Encounter.NotFound", $"Encounter '{request.Id}' was not found."));

        try
        {
            encounter.Cancel(request.Reason);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Encounter.InvalidStatus", ex.Message));
        }

        repository.Update(encounter);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
