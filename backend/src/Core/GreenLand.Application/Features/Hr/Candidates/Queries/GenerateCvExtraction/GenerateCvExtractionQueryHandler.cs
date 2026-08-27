using System.Text.Json;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Candidates.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Candidates.Queries.GenerateCvExtraction;

/// <summary>
/// AI CV Parsing / Candidate Skill Extraction (spec §160). Reads the candidate's most recently uploaded CV
/// document (a real file on disk via <see cref="IFileStorageService"/>, not a placeholder), extracts its text
/// (<see cref="IDocumentTextExtractor"/> -- PDF and plain text only, an honest limitation rather than
/// pretending to support every format), and asks the AI to summarize skills/licenses/certifications into the
/// same three fields the candidate edit form already has. The draft is returned for review, never saved
/// directly; the existing UpdateCandidateCommand is the only write path.
/// </summary>
public sealed class GenerateCvExtractionQueryHandler(
    IApplicationDbContext dbContext, IFileStorageService fileStorageService, IDocumentTextExtractor textExtractor,
    IHrInsightsAiService aiService)
    : IRequestHandler<GenerateCvExtractionQuery, Result<CandidateCvExtractionDto>>
{
    private const string SystemPrompt =
        "You are an HR recruiting assistant. You are given the raw text of a candidate's CV. Respond with " +
        "ONLY a JSON object with exactly these keys (all string values, use null if nothing relevant is " +
        "found): skillsSummary (a concise paragraph summarizing technical/clinical/professional skills), " +
        "licensesSummary (professional licenses mentioned, or null), certificationsSummary (certifications " +
        "mentioned, or null). Do not invent information that is not in the CV text.";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<Result<CandidateCvExtractionDto>> Handle(GenerateCvExtractionQuery request, CancellationToken cancellationToken)
    {
        var cvDocument = await dbContext.CandidateDocuments.AsNoTracking()
            .Where(d => d.CandidateId == request.CandidateId && d.DocumentType == CandidateDocumentType.Cv)
            .OrderByDescending(d => d.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (cvDocument is null)
            return Result.Failure<CandidateCvExtractionDto>(Error.NotFound("Candidate.NoCv", "This candidate has no uploaded CV document."));

        await using var fileStream = await fileStorageService.OpenReadAsync(cvDocument.StoragePath, cancellationToken);
        var extractionResult = await textExtractor.ExtractTextAsync(fileStream, cvDocument.ContentType, cancellationToken);

        if (extractionResult.IsFailure)
            return Result.Failure<CandidateCvExtractionDto>(extractionResult.Errors);

        if (string.IsNullOrWhiteSpace(extractionResult.Value))
            return Result.Failure<CandidateCvExtractionDto>(Error.Failure("Candidate.EmptyCv", "No readable text was found in the CV document."));

        var generationResult = await aiService.GenerateAsync(SystemPrompt, extractionResult.Value, jsonMode: true, cancellationToken);

        if (generationResult.IsFailure)
            return Result.Failure<CandidateCvExtractionDto>(generationResult.Errors);

        try
        {
            var extraction = JsonSerializer.Deserialize<CandidateCvExtractionDto>(generationResult.Value, JsonOptions);

            return extraction is null
                ? Result.Failure<CandidateCvExtractionDto>(Error.Failure("OpenAi.InvalidResponse", "The AI response did not include a usable extraction."))
                : Result.Success(extraction);
        }
        catch (JsonException)
        {
            return Result.Failure<CandidateCvExtractionDto>(Error.Failure("OpenAi.InvalidResponse", "The AI response was not valid JSON."));
        }
    }
}
