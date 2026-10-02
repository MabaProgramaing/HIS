using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Integration;
using MediatR;

namespace GreenLand.Application.Features.Integrations.ClientApplications.Commands.SetClientApplicationActive;

public sealed class SetClientApplicationActiveCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<SetClientApplicationActiveCommand, Result>
{
    public async Task<Result> Handle(SetClientApplicationActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ClientApplication>();
        var application = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (application is null)
            return Result.Failure(Error.NotFound("ClientApplication.NotFound", $"Client application '{request.Id}' was not found."));

        if (request.IsActive)
            application.Reactivate();
        else
            application.Deactivate();

        repository.Update(application);
        dbContext.IntegrationAuditEntries.Add(IntegrationAuditEntry.Record(
            request.IsActive ? IntegrationAuditEvent.ApplicationReactivated : IntegrationAuditEvent.ApplicationDeactivated,
            $"'{application.Name}' {(request.IsActive ? "reactivated" : "deactivated")}",
            dateTimeProvider.UtcNow, application.Id, actor: currentUser.Username));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
