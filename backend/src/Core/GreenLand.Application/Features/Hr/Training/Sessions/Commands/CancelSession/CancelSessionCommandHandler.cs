using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Training.Sessions.Commands.CancelSession;

public sealed class CancelSessionCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<CancelSessionCommand, Result>
{
    public async Task<Result> Handle(CancelSessionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<TrainingSession>();
        var session = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (session is null)
            return Result.Failure(Error.NotFound("TrainingSession.NotFound", $"Training session '{request.Id}' was not found."));

        if (session.Status != TrainingSessionStatus.Scheduled)
            return Result.Failure(Error.Conflict("TrainingSession.NotScheduled", "Only a scheduled session can be cancelled."));

        session.Cancel();

        repository.Update(session);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
