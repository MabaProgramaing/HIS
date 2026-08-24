using System.Text.Json;
using FluentValidation;

namespace GreenLand.Application.Features.Emr.ClinicalNoteTemplates.Commands.PublishClinicalNoteTemplateVersion;

public sealed class PublishClinicalNoteTemplateVersionCommandValidator : AbstractValidator<PublishClinicalNoteTemplateVersionCommand>
{
    public PublishClinicalNoteTemplateVersionCommandValidator()
    {
        RuleFor(x => x.ClinicalNoteTemplateId).NotEmpty();
        RuleFor(x => x.FieldDefinitionsJson)
            .NotEmpty()
            .Must(BeWellFormedJsonArray)
            .WithMessage("Field definitions must be a well-formed JSON array.");
    }

    private static bool BeWellFormedJsonArray(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Array;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
