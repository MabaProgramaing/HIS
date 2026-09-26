using System.Text.Json;
using FluentValidation;

namespace GreenLand.Application.Features.Emr.ClinicalNoteTemplates.Commands.PublishClinicalNoteTemplateVersion;

public sealed class PublishClinicalNoteTemplateVersionCommandValidator : AbstractValidator<PublishClinicalNoteTemplateVersionCommand>
{
    // The types the Clinical Notes tab can actually render. A schema is a contract with every
    // future note authored under it, so anything outside this set is refused at publish time
    // rather than surfacing as an "unsupported field" in front of a clinician.
    private static readonly HashSet<string> SupportedTypes =
        ["Text", "Numeric", "Date", "Time", "Dropdown", "Checkbox", "Radio"];

    private static readonly HashSet<string> TypesRequiringOptions = ["Dropdown", "Radio"];

    public PublishClinicalNoteTemplateVersionCommandValidator()
    {
        RuleFor(x => x.ClinicalNoteTemplateId).NotEmpty();
        RuleFor(x => x.FieldDefinitionsJson)
            .NotEmpty()
            .Custom((json, context) =>
            {
                var error = ValidateSchema(json);

                if (error is not null)
                    context.AddFailure(nameof(PublishClinicalNoteTemplateVersionCommand.FieldDefinitionsJson), error);
            });
    }

    private static string? ValidateSchema(string json)
    {
        JsonDocument document;

        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return "Field definitions must be a well-formed JSON array.";
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Array)
                return "Field definitions must be a well-formed JSON array.";

            if (document.RootElement.GetArrayLength() == 0)
                return "A template version must define at least one field.";

            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var index = 0;

            foreach (var field in document.RootElement.EnumerateArray())
            {
                index++;

                if (field.ValueKind != JsonValueKind.Object)
                    return $"Field {index} is not an object.";

                if (!field.TryGetProperty("id", out var id) || id.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(id.GetString()))
                    return $"Field {index} needs a non-empty string 'id'.";

                if (!seenIds.Add(id.GetString()!))
                    return $"Field id '{id.GetString()}' is used more than once.";

                if (!field.TryGetProperty("label", out var label) || label.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(label.GetString()))
                    return $"Field '{id.GetString()}' needs a non-empty 'label'.";

                if (!field.TryGetProperty("type", out var type) || type.ValueKind != JsonValueKind.String || !SupportedTypes.Contains(type.GetString()!))
                    return $"Field '{id.GetString()}' has an unsupported type. Supported: {string.Join(", ", SupportedTypes)}.";

                if (field.TryGetProperty("required", out var required)
                    && required.ValueKind != JsonValueKind.True && required.ValueKind != JsonValueKind.False)
                    return $"Field '{id.GetString()}': 'required' must be a boolean.";

                var hasOptions = field.TryGetProperty("options", out var options) && options.ValueKind != JsonValueKind.Null;

                if (TypesRequiringOptions.Contains(type.GetString()!))
                {
                    if (!hasOptions || options.ValueKind != JsonValueKind.Array || options.GetArrayLength() < 2)
                        return $"Field '{id.GetString()}' ({type.GetString()}) needs an 'options' array with at least two choices.";

                    foreach (var option in options.EnumerateArray())
                    {
                        if (option.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(option.GetString()))
                            return $"Field '{id.GetString()}': every option must be a non-empty string.";
                    }
                }
            }
        }

        return null;
    }
}
