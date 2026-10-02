using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Integration;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Integrations.ApiKeys.Commands.IssueApiKey;

public sealed class IssueApiKeyCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<IssueApiKeyCommand, Result<IssuedApiKeyDto>>
{
    /// <summary>A handful of live credentials per application is plenty; more is sprawl nobody is tracking.</summary>
    public const int MaxActiveKeys = 5;

    public async Task<Result<IssuedApiKeyDto>> Handle(IssueApiKeyCommand request, CancellationToken cancellationToken)
    {
        var application = await dbContext.ClientApplications.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == request.ClientApplicationId, cancellationToken);

        if (application is null)
            return Result.Failure<IssuedApiKeyDto>(Error.NotFound("ClientApplication.NotFound", "The client application was not found."));

        if (!application.IsActive)
            return Result.Failure<IssuedApiKeyDto>(Error.Conflict("ClientApplication.Inactive", "Keys cannot be issued to a deactivated application."));

        var now = dateTimeProvider.UtcNow;
        var live = (await dbContext.ApiKeys.AsNoTracking()
                .Where(k => k.ClientApplicationId == application.Id)
                .ToListAsync(cancellationToken))
            .Count(k => k.IsUsable(now));

        if (live >= MaxActiveKeys)
        {
            return Result.Failure<IssuedApiKeyDto>(Error.Conflict(
                "ApiKey.TooManyActive", $"An application can hold at most {MaxActiveKeys} live keys; revoke or let one expire first."));
        }

        var issued = ApiKeyGenerator.Generate();
        var expiresAt = request.ExpiresInDays is { } days ? now.AddDays(days) : (DateTimeOffset?)null;
        var key = ApiKey.Issue(application.Id, issued.Prefix, issued.Hash, request.Label, now, expiresAt);

        dbContext.ApiKeys.Add(key);
        dbContext.IntegrationAuditEntries.Add(IntegrationAuditEntry.Record(
            IntegrationAuditEvent.KeyIssued,
            $"Issued key {issued.Prefix} to '{application.Name}'" + (expiresAt is null ? " (no expiry)" : $", expiring {expiresAt:yyyy-MM-dd}"),
            now, application.Id, key.Id, currentUser.Username));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new IssuedApiKeyDto(key.Id, issued.Prefix, issued.FullKey, expiresAt));
    }
}
