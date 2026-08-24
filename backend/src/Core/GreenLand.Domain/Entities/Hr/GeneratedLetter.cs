using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>An audit record of one letter generation (spec §94) -- the merged output is stored so it
/// can be re-viewed/re-downloaded later without re-resolving placeholders against data that may since
/// have changed (e.g. a later salary revision should not silently alter a certificate already issued).</summary>
public sealed class GeneratedLetter : AuditableEntity
{
    public string LetterNumber { get; private set; } = null!;

    public Guid TemplateId { get; private set; }

    public Guid EmployeeId { get; private set; }

    public string RenderedContent { get; private set; } = null!;

    public string GeneratedBy { get; private set; } = null!;

    private GeneratedLetter()
    {
    }

    public static GeneratedLetter Create(string letterNumber, Guid templateId, Guid employeeId, string renderedContent, string generatedBy)
    {
        if (string.IsNullOrWhiteSpace(letterNumber))
            throw new ArgumentException("Letter number is required.", nameof(letterNumber));

        if (templateId == Guid.Empty)
            throw new ArgumentException("Template is required.", nameof(templateId));

        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (string.IsNullOrWhiteSpace(renderedContent))
            throw new ArgumentException("Rendered content is required.", nameof(renderedContent));

        return new GeneratedLetter
        {
            LetterNumber = letterNumber.Trim().ToUpperInvariant(),
            TemplateId = templateId,
            EmployeeId = employeeId,
            RenderedContent = renderedContent,
            GeneratedBy = string.IsNullOrWhiteSpace(generatedBy) ? "system" : generatedBy.Trim()
        };
    }
}
