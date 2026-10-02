using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Integration;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Integrations.ClientApplications.Commands.CreateClientApplication;

public sealed class CreateClientApplicationCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CreateClientApplicationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateClientApplicationCommand request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();

        if (await dbContext.ClientApplications.AsNoTracking().AnyAsync(a => a.Name == name, cancellationToken))
            return Result.Failure<Guid>(Error.Conflict("ClientApplication.DuplicateName", $"A client application named '{name}' already exists."));

        if (await ScopeValidation.CheckAsync(dbContext, request.Scopes, cancellationToken) is { } scopeError)
            return Result.Failure<Guid>(scopeError);

        var application = ClientApplication.Create(name, request.Description, request.Scopes);

        dbContext.ClientApplications.Add(application);
        dbContext.IntegrationAuditEntries.Add(IntegrationAuditEntry.Record(
            IntegrationAuditEvent.ApplicationCreated,
            $"Created '{application.Name}' with scopes: {application.ScopeList}",
            dateTimeProvider.UtcNow, application.Id, actor: currentUser.Username));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(application.Id);
    }
}
