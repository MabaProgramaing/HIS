using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Applications.Commands.RejectApplication;

public sealed class RejectApplicationCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RejectApplicationCommand, Result>
{
    public async Task<Result> Handle(RejectApplicationCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<JobApplication>();

        var application = await repository.GetByIdAsync(request.ApplicationId, cancellationToken);

        if (application is null)
            return Result.Failure(Error.NotFound("Application.NotFound", $"Application '{request.ApplicationId}' was not found."));

        if (!application.IsActive)
            return Result.Failure(Error.Conflict("Application.NotActive", "This application has already reached a terminal stage."));

        var fromStage = application.Stage;
        var now = dateTimeProvider.UtcNow;

        application.Reject(request.Reason, now);
        repository.Update(application);

        var history = ApplicationStageHistory.Create(application.Id, fromStage, ApplicationStage.Rejected, now, currentUser.Username, request.Reason);
        await unitOfWork.Repository<ApplicationStageHistory>().AddAsync(history, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
