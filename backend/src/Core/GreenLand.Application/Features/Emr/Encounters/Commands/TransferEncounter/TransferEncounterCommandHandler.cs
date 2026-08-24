using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.Encounters.Commands.TransferEncounter;

public sealed class TransferEncounterCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<TransferEncounterCommand, Result>
{
    public async Task<Result> Handle(TransferEncounterCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Encounter>();

        var encounter = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (encounter is null)
            return Result.Failure(Error.NotFound("Encounter.NotFound", $"Encounter '{request.Id}' was not found."));

        try
        {
            encounter.Transfer(request.Department, request.Location, request.Reason, dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Encounter.InvalidStatus", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("Encounter.InvalidTransfer", ex.Message));
        }

        repository.Update(encounter);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
