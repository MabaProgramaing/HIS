using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.Encounters.Commands.CompleteEncounter;

public sealed class CompleteEncounterCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CompleteEncounterCommand, Result>
{
    public async Task<Result> Handle(CompleteEncounterCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Encounter>();

        var encounter = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (encounter is null)
            return Result.Failure(Error.NotFound("Encounter.NotFound", $"Encounter '{request.Id}' was not found."));

        try
        {
            encounter.Complete(dateTimeProvider.UtcNow, request.Disposition, request.DispositionNotes);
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
