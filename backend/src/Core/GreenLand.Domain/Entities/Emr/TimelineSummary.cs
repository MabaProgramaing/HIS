using System.Text.Json;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// What a timeline entry says, in a form the client can render in the reader's language. <see cref="English"/>
/// is stored as the entry's <c>Summary</c> (the fallback, and what audit and search read); <see cref="Key"/> plus the
/// parameters let the client render <c>emr.timeline.&lt;Key&gt;</c> instead. Parameters are split by kind so the client
/// never guesses: <see cref="Enums"/> hold raw API enum values it translates through its enum vocabulary, while
/// <see cref="Text"/> holds names and free text it shows exactly as written.
/// </summary>
public sealed record TimelineSummary(
    string Key,
    string English,
    IReadOnlyDictionary<string, string?>? Text = null,
    IReadOnlyDictionary<string, string?>? Enums = null)
{
    /// <summary>The parameters as stored JSON -- <c>{"text":{...},"enum":{...}}</c> -- or null when there are none.</summary>
    public string? ParamsJson()
    {
        var hasText = Text is { Count: > 0 };
        var hasEnums = Enums is { Count: > 0 };
        if (!hasText && !hasEnums)
            return null;

        return JsonSerializer.Serialize(new Dictionary<string, IReadOnlyDictionary<string, string?>>
        {
            ["text"] = Text ?? new Dictionary<string, string?>(),
            ["enum"] = Enums ?? new Dictionary<string, string?>(),
        });
    }
}
