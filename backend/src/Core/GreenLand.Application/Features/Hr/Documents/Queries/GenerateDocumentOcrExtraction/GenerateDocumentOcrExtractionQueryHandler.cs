using System.Text.Json;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Documents.DTOs;
using MediatR;

namespace GreenLand.Application.Features.Hr.Documents.Queries.GenerateDocumentOcrExtraction;

/// <summary>
/// AI Document OCR / Credential Data Extraction (spec §160). Reads a document's text (PDF/plain text via
/// <see cref="IDocumentTextExtractor"/>) and asks the AI to suggest values for the same metadata fields the
/// employee document upload form (and, equivalently, the credential create form) already has. Nothing is
/// persisted here -- the suggestion is returned for review, never saved directly.
/// </summary>
public sealed class GenerateDocumentOcrExtractionQueryHandler(IDocumentTextExtractor textExtractor, IHrInsightsAiService aiService)
    : IRequestHandler<GenerateDocumentOcrExtractionQuery, Result<DocumentOcrExtractionDto>>
{
    private const string SystemPrompt =
        "You are an HR document processing assistant. You are given the raw text of a scanned or exported " +
        "official document (a license, certificate, ID, or similar). Respond with ONLY a JSON object with " +
        "exactly these keys: documentNumber (string or null), issueDate (string in yyyy-MM-dd format, or " +
        "null), expiryDate (string in yyyy-MM-dd format, or null), issuer (the issuing authority/organization, " +
        "string or null), country (string or null). Do not invent information that is not in the text.";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<Result<DocumentOcrExtractionDto>> Handle(GenerateDocumentOcrExtractionQuery request, CancellationToken cancellationToken)
    {
        var extractionResult = await textExtractor.ExtractTextAsync(request.FileContent, request.ContentType, cancellationToken);

        if (extractionResult.IsFailure)
            return Result.Failure<DocumentOcrExtractionDto>(extractionResult.Errors);

        if (string.IsNullOrWhiteSpace(extractionResult.Value))
            return Result.Failure<DocumentOcrExtractionDto>(Error.Failure("Document.EmptyContent", "No readable text was found in the document."));

        var generationResult = await aiService.GenerateAsync(SystemPrompt, extractionResult.Value, jsonMode: true, cancellationToken);

        if (generationResult.IsFailure)
            return Result.Failure<DocumentOcrExtractionDto>(generationResult.Errors);

        try
        {
            var raw = JsonSerializer.Deserialize<RawExtraction>(generationResult.Value, JsonOptions);

            if (raw is null)
                return Result.Failure<DocumentOcrExtractionDto>(Error.Failure("OpenAi.InvalidResponse", "The AI response did not include a usable extraction."));

            return Result.Success(new DocumentOcrExtractionDto(
                raw.DocumentNumber,
                DateOnly.TryParse(raw.IssueDate, out var issueDate) ? issueDate : null,
                DateOnly.TryParse(raw.ExpiryDate, out var expiryDate) ? expiryDate : null,
                raw.Issuer,
                raw.Country));
        }
        catch (JsonException)
        {
            return Result.Failure<DocumentOcrExtractionDto>(Error.Failure("OpenAi.InvalidResponse", "The AI response was not valid JSON."));
        }
    }

    private sealed record RawExtraction(string? DocumentNumber, string? IssueDate, string? ExpiryDate, string? Issuer, string? Country);
}
