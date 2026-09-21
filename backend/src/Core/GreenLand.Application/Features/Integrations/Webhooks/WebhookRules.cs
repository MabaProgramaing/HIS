using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Features.Integrations.Webhooks;

public static class WebhookRules
{
    /// <summary>A handful of endpoints per application is plenty; more is sprawl nobody is tracking.</summary>
    public const int MaxSubscriptionsPerApplication = 10;

    public static Error NotConfigured { get; } = Error.Failure(
        "Webhook.NotConfigured", "Webhooks are switched off: no signing key is configured on the server.");

    /// <summary>Whether this URL and set of event types may be saved for this application.</summary>
    public static Error? Check(ClientApplication application, string? url, IReadOnlyCollection<string> eventTypes, WebhookOptions options)
    {
        if (WebhookUrlPolicy.Validate(url, options.AllowLocalTargets) is { } urlProblem)
            return Error.Validation("Webhook.InvalidUrl", urlProblem);

        var requested = eventTypes.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()).Distinct().ToList();

        if (requested.Count == 0)
            return Error.Validation("Webhook.NoEvents", "A webhook must listen for at least one event type.");

        var unknown = requested.Where(t => WebhookEventTypes.Find(t) is null).ToList();

        if (unknown.Count > 0)
            return Error.Validation("Webhook.UnknownEvent", $"Not a subscribable event type: {string.Join(", ", unknown)}.");

        // An application is only told what it could have read: the scope that guards the data guards the event.
        var missing = requested
            .Select(t => WebhookEventTypes.Find(t)!)
            .Where(d => !application.Scopes.Contains(d.RequiredScope))
            .Select(d => $"{d.Type} (needs {d.RequiredScope})")
            .ToList();

        return missing.Count == 0
            ? null
            : Error.Validation("Webhook.ScopeMissing", $"'{application.Name}' lacks the scope for: {string.Join(", ", missing)}.");
    }

    public static Task<int> CountForApplicationAsync(IApplicationDbContext dbContext, Guid applicationId, CancellationToken cancellationToken) =>
        dbContext.WebhookSubscriptions.AsNoTracking().CountAsync(s => s.ClientApplicationId == applicationId, cancellationToken);
}
