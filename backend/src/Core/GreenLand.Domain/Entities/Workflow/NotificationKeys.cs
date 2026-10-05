using System.Text.Json;

namespace GreenLand.Domain.Entities.Workflow;

/// <summary>
/// What lets a client show a notification in the reader's language. The English title and body are still
/// stored (the fallback, and what e-mail uses); clients render <c>notifications.messages.&lt;TitleKey&gt;</c> and
/// <c>...&lt;BodyKey&gt;</c> with the parameters instead. <see cref="Text"/> parameters are shown as written
/// (a task title, a definition name); <see cref="Values"/> are fixed words the client translates through
/// <c>notifications.values.&lt;value&gt;</c> (e.g. an outcome). A null key means that part has no template --
/// a definition-authored task title as the body, say -- and the stored English is shown.
/// </summary>
public sealed record NotificationKeys(
    string? TitleKey,
    string? BodyKey = null,
    IReadOnlyDictionary<string, string?>? Text = null,
    IReadOnlyDictionary<string, string?>? Values = null)
{
    /// <summary>The parameters as stored JSON -- <c>{"text":{...},"values":{...}}</c> -- or null when there are none.</summary>
    public string? ParamsJson()
    {
        if (Text is not { Count: > 0 } && Values is not { Count: > 0 })
            return null;

        return JsonSerializer.Serialize(new Dictionary<string, IReadOnlyDictionary<string, string?>>
        {
            ["text"] = Text ?? new Dictionary<string, string?>(),
            ["values"] = Values ?? new Dictionary<string, string?>(),
        });
    }
}
