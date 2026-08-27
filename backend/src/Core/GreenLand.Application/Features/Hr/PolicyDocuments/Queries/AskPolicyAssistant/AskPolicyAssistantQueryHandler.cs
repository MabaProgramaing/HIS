using System.Text;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Dashboards.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Hr.PolicyDocuments.Queries.AskPolicyAssistant;

/// <summary>
/// AI HR Policy Assistant (spec §160) -- the whole reason the PolicyDocument repository exists first. Every
/// active policy document's real text is read at query time (cheap local parsing, no AI call) and given to
/// the AI as the *only* source of truth; the system prompt forbids answering from outside knowledge and
/// requires an honest "not covered" answer when the policies don't address the question. This is a v1
/// stuff-everything-into-context design deliberately chosen for a hospital-scale policy library (a handful to
/// low hundreds of documents) -- a growing library well past the model's context budget would need real
/// retrieval (embeddings + a vector search) instead of this, a known scaling limit, not hidden.
/// </summary>
public sealed class AskPolicyAssistantQueryHandler(
    IApplicationDbContext dbContext, IFileStorageService fileStorageService, IDocumentTextExtractor textExtractor,
    IHrInsightsAiService aiService, ILogger<AskPolicyAssistantQueryHandler> logger)
    : IRequestHandler<AskPolicyAssistantQuery, Result<HrReportSummaryDto>>
{
    private const int MaxContextCharacters = 60_000;

    private const string SystemPrompt =
        "You are an HR policy assistant for a hospital. You are given the full text of the hospital's official " +
        "policy documents below, and an employee's question. Answer using ONLY the information in these " +
        "documents. If the documents do not cover the question, say plainly that this isn't covered in the " +
        "available policies and suggest the employee contact HR directly -- never answer from outside/general " +
        "knowledge, and never guess. Cite which policy document (by title) your answer comes from.";

    public async Task<Result<HrReportSummaryDto>> Handle(AskPolicyAssistantQuery request, CancellationToken cancellationToken)
    {
        var documents = await dbContext.PolicyDocuments.AsNoTracking()
            .Where(d => d.IsActive)
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync(cancellationToken);

        if (documents.Count == 0)
            return Result.Success(new HrReportSummaryDto("No policy documents have been uploaded yet, so this question cannot be answered from official policy. Please contact HR directly."));

        var context = new StringBuilder();
        var includedCount = 0;

        foreach (var document in documents)
        {
            if (context.Length >= MaxContextCharacters)
            {
                logger.LogWarning(
                    "Policy Assistant context budget ({Budget} chars) reached after {Included}/{Total} documents -- remaining documents were not included.",
                    MaxContextCharacters, includedCount, documents.Count);
                break;
            }

            await using var stream = await fileStorageService.OpenReadAsync(document.StoragePath, cancellationToken);
            var extraction = await textExtractor.ExtractTextAsync(stream, document.ContentType, cancellationToken);

            if (extraction.IsFailure || string.IsNullOrWhiteSpace(extraction.Value))
                continue;

            context.AppendLine($"=== Policy Document: {document.Title}{(document.Category is null ? "" : $" ({document.Category})")} ===");
            context.AppendLine(extraction.Value);
            context.AppendLine();
            includedCount++;
        }

        if (includedCount == 0)
            return Result.Failure<HrReportSummaryDto>(Error.Failure("PolicyAssistant.NoReadableDocuments", "No policy documents could be read (unsupported format or empty content)."));

        var userPrompt = $"Policy documents:\n\n{context}\n\nEmployee question: {request.Question}";

        var generationResult = await aiService.GenerateAsync(SystemPrompt, userPrompt, jsonMode: false, cancellationToken);

        return generationResult.IsFailure
            ? Result.Failure<HrReportSummaryDto>(generationResult.Errors)
            : Result.Success(new HrReportSummaryDto(generationResult.Value));
    }
}
