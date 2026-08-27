using System.Text;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Canvas.Parser;
using Microsoft.Extensions.Logging;

namespace GreenLand.Infrastructure.Services;

public sealed class DocumentTextExtractor(ILogger<DocumentTextExtractor> logger) : IDocumentTextExtractor
{
    public async Task<Result<string>> ExtractTextAsync(Stream content, string contentType, CancellationToken cancellationToken = default)
    {
        try
        {
            if (contentType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase))
                return Result.Success(ExtractFromPdf(content));

            if (contentType.StartsWith("text/", StringComparison.OrdinalIgnoreCase))
            {
                using var reader = new StreamReader(content, Encoding.UTF8);
                return Result.Success(await reader.ReadToEndAsync(cancellationToken));
            }

            return Result.Failure<string>(Error.Validation(
                "DocumentTextExtractor.UnsupportedFormat", $"'{contentType}' documents cannot be read for AI processing yet -- only PDF and plain text are supported."));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to extract text from a {ContentType} document.", contentType);
            return Result.Failure<string>(Error.Failure("DocumentTextExtractor.ExtractionFailed", "The document could not be read."));
        }
    }

    private static string ExtractFromPdf(Stream content)
    {
        using var pdfReader = new PdfReader(content);
        using var pdfDocument = new PdfDocument(pdfReader);

        var sb = new StringBuilder();

        for (var pageNumber = 1; pageNumber <= pdfDocument.GetNumberOfPages(); pageNumber++)
            sb.AppendLine(PdfTextExtractor.GetTextFromPage(pdfDocument.GetPage(pageNumber)));

        return sb.ToString();
    }
}
