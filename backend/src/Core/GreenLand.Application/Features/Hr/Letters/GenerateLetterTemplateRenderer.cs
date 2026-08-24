namespace GreenLand.Application.Features.Hr.Letters;

/// <summary>Merges a <c>{{Placeholder}}</c>-style body template against a resolved value set (spec §94).</summary>
public static class GenerateLetterTemplateRenderer
{
    public static string Render(string bodyTemplate, IReadOnlyDictionary<string, string> values)
    {
        var rendered = bodyTemplate;

        foreach (var (key, value) in values)
            rendered = rendered.Replace("{{" + key + "}}", value);

        return rendered;
    }
}
