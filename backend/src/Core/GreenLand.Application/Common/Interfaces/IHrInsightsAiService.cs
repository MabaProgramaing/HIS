using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Common.Interfaces;

/// <summary>
/// Narrative text generation over already-computed HR data (spec §160 "HR Report Summaries") -- the caller
/// builds the prompt from real, already-authorized query results; this service only turns that into prose.
/// It must never be asked to make or imply a sensitive employment decision (termination, discipline, hiring
/// rejection, salary reduction, promotion denial) per the spec's own AI guardrail.
/// </summary>
public interface IHrInsightsAiService
{
    Task<Result<string>> SummarizeAsync(string systemPrompt, string userPrompt, CancellationToken cancellationToken = default);
}
