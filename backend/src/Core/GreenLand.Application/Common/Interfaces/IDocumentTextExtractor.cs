using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Common.Interfaces;

/// <summary>
/// Extracts plain text from an uploaded document (spec §160 CV Parsing / Document OCR) so it can be fed to
/// <see cref="IHrInsightsAiService"/>. Deliberately narrow: only formats this can honestly read are
/// supported (PDF, plain text) -- an unsupported format (e.g. a scanned image, DOCX) returns a clear failure
/// rather than silently returning garbage or an empty string.
/// </summary>
public interface IDocumentTextExtractor
{
    Task<Result<string>> ExtractTextAsync(Stream content, string contentType, CancellationToken cancellationToken = default);
}
