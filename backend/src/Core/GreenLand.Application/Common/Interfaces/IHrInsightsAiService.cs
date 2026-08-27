using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Common.Interfaces;

/// <summary>
/// Text generation over already-computed HR data (spec §160 AI Capabilities) -- the caller builds the prompt
/// from real, already-authorized data; this service only turns that into prose or structured JSON (when
/// <paramref name="jsonMode"/> is set, the caller is responsible for describing the exact JSON shape it wants
/// in the prompt and for parsing the result). It must never be asked to make or imply a sensitive employment
/// decision (termination, discipline, hiring rejection, salary reduction, promotion denial) per the spec's own
/// AI guardrail.
/// </summary>
public interface IHrInsightsAiService
{
    Task<Result<string>> GenerateAsync(string systemPrompt, string userPrompt, bool jsonMode = false, CancellationToken cancellationToken = default);
}
