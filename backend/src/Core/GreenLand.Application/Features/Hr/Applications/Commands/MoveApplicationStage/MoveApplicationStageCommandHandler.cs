using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Applications.Commands.MoveApplicationStage;

public sealed class MoveApplicationStageCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<MoveApplicationStageCommand, Result>
{
    public async Task<Result> Handle(MoveApplicationStageCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<JobApplication>();

        var application = await repository.GetByIdAsync(request.ApplicationId, cancellationToken);

        if (application is null)
            return Result.Failure(Error.NotFound("Application.NotFound", $"Application '{request.ApplicationId}' was not found."));

        if (!application.IsActive)
            return Result.Failure(Error.Conflict("Application.NotActive", "This application has already reached a terminal stage."));

        if (request.Stage is ApplicationStage.Rejected or ApplicationStage.Hired)
            return Result.Failure(Error.Validation("Application.UseDedicatedAction", "Use the Reject or Hire action to move into a terminal stage."));

        var fromStage = application.Stage;

        application.MoveToStage(request.Stage, dateTimeProvider.UtcNow);

        repository.Update(application);

        var history = ApplicationStageHistory.Create(
            application.Id, fromStage, request.Stage, dateTimeProvider.UtcNow, currentUser.Username, request.Notes);

        await unitOfWork.Repository<ApplicationStageHistory>().AddAsync(history, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
