using System.Net.Http.Json;
using System.Text.Json;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GreenLand.Infrastructure.Services;

public sealed class OpenAiHrInsightsService(
    HttpClient httpClient, IOptions<OpenAiSettings> options, ILogger<OpenAiHrInsightsService> logger) : IHrInsightsAiService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<Result<string>> SummarizeAsync(string systemPrompt, string userPrompt, CancellationToken cancellationToken = default)
    {
        var settings = options.Value;

        if (!settings.IsConfigured)
        {
            logger.LogWarning("OpenAi:ApiKey is not configured -- cannot generate an AI summary.");
            return Result.Failure<string>(Error.Failure("OpenAi.NotConfigured", "AI summaries are not configured on this environment."));
        }

        var request = new ChatCompletionRequest(
            settings.Model,
            [new ChatMessage("system", systemPrompt), new ChatMessage("user", userPrompt)],
            0.3);

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "chat/completions")
        {
            Content = JsonContent.Create(request, options: JsonOptions),
        };
        httpRequest.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", settings.ApiKey);

        try
        {
            using var httpResponse = await httpClient.SendAsync(httpRequest, cancellationToken);

            if (!httpResponse.IsSuccessStatusCode)
            {
                var body = await httpResponse.Content.ReadAsStringAsync(cancellationToken);
                logger.LogError("OpenAI chat completion request failed with {StatusCode}: {Body}", httpResponse.StatusCode, body);
                return Result.Failure<string>(Error.Failure("OpenAi.RequestFailed", "The AI summary service returned an error."));
            }

            var payload = await httpResponse.Content.ReadFromJsonAsync<ChatCompletionResponse>(JsonOptions, cancellationToken);
            var content = payload?.Choices?.FirstOrDefault()?.Message?.Content;

            if (string.IsNullOrWhiteSpace(content))
            {
                logger.LogError("OpenAI chat completion response had no content.");
                return Result.Failure<string>(Error.Failure("OpenAi.EmptyResponse", "The AI summary service returned an empty response."));
            }

            return Result.Success(content.Trim());
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogError(ex, "OpenAI chat completion request could not be completed.");
            return Result.Failure<string>(Error.Failure("OpenAi.Unreachable", "The AI summary service could not be reached."));
        }
    }

    private sealed record ChatCompletionRequest(string Model, ChatMessage[] Messages, double Temperature);

    private sealed record ChatMessage(string Role, string Content);

    private sealed record ChatCompletionResponse(ChatChoice[]? Choices);

    private sealed record ChatChoice(ChatMessage? Message);
}
