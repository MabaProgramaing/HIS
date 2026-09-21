using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Integration;
using MediatR;

namespace GreenLand.Application.Features.Integrations.ClientApplications.Commands.UpdateClientApplication;

public sealed class UpdateClientApplicationCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<UpdateClientApplicationCommand, Result>
{
    public async Task<Result> Handle(UpdateClientApplicationCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ClientApplication>();
        var application = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (application is null)
            return Result.Failure(Error.NotFound("ClientApplication.NotFound", $"Client application '{request.Id}' was not found."));

        if (await ScopeValidation.CheckAsync(dbContext, request.Scopes, cancellationToken) is { } scopeError)
            return Result.Failure(scopeError);

        var before = application.ScopeList;
        application.Update(request.Description, request.Scopes);

        repository.Update(application);
        dbContext.IntegrationAuditEntries.Add(IntegrationAuditEntry.Record(
            IntegrationAuditEvent.ApplicationUpdated,
            $"Scopes changed from [{before}] to [{application.ScopeList}]",
            dateTimeProvider.UtcNow, application.Id, actor: currentUser.Username));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
