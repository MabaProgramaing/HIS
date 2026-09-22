using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Integration;
using MediatR;

namespace GreenLand.Application.Features.Integrations.ClientApplications.Commands.SetClientApplicationAccessLimits;

public sealed class SetClientApplicationAccessLimitsCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<SetClientApplicationAccessLimitsCommand, Result>
{
    public async Task<Result> Handle(SetClientApplicationAccessLimitsCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ClientApplication>();
        var application = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (application is null)
            return Result.Failure(Error.NotFound("ClientApplication.NotFound", $"Client application '{request.Id}' was not found."));

        var before = Describe(application);

        try
        {
            application.SetAccessLimits(request.AllowedIpRanges, request.RateLimitPerMinute);
        }
        catch (ArgumentException exception)
        {
            return Result.Failure(Error.Validation("ClientApplication.InvalidAccessLimits", exception.Message));
        }

        repository.Update(application);
        dbContext.IntegrationAuditEntries.Add(IntegrationAuditEntry.Record(
            IntegrationAuditEvent.ApplicationUpdated,
            $"Access limits of '{application.Name}' changed from [{before}] to [{Describe(application)}]",
            dateTimeProvider.UtcNow, application.Id, actor: currentUser.Username));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    private static string Describe(ClientApplication application) =>
        $"from {(application.AllowedIpRangeList.Length == 0 ? "anywhere" : application.AllowedIpRangeList)}, " +
        $"{(application.RateLimitPerMinute is { } limit ? limit.ToString() + "/min" : "default rate")}";
}
