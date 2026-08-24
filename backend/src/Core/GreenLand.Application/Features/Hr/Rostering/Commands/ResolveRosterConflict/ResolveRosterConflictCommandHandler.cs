using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Rostering.Commands.ResolveRosterConflict;

public sealed class ResolveRosterConflictCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ResolveRosterConflictCommand, Result>
{
    public async Task<Result> Handle(ResolveRosterConflictCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<RosterConflict>();
        var conflict = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (conflict is null)
            return Result.Failure(Error.NotFound("RosterConflict.NotFound", $"Roster conflict '{request.Id}' was not found."));

        conflict.Resolve(dateTimeProvider.UtcNow);
        repository.Update(conflict);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
