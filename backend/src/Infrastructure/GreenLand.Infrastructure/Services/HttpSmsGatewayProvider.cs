using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using GreenLand.Application.Features.Billing.Notifications;
using Microsoft.Extensions.Options;

namespace GreenLand.Infrastructure.Services;

/// <summary>Sends SMS through the HTTP gateway described by <see cref="SmsGatewaySettings"/>.</summary>
public sealed class HttpSmsGatewayProvider(IHttpClientFactory httpClientFactory, IOptions<SmsGatewaySettings> options) : ISmsProvider
{
    public const string HttpClientName = "sms-gateway";

    public bool IsConfigured => options.Value.IsConfigured;

    public async Task SendAsync(string recipient, string title, string body, CancellationToken cancellationToken)
    {
        var settings = options.Value;

        if (!settings.IsConfigured)
            throw new InvalidOperationException("The SMS gateway is not configured.");

        var url = Fill(settings.Url, recipient, body, settings.SenderId, Uri.EscapeDataString);
        var post = string.Equals(settings.Method, "POST", StringComparison.OrdinalIgnoreCase);
        using var request = new HttpRequestMessage(post ? HttpMethod.Post : HttpMethod.Get, url);

        if (post)
        {
            var json = settings.ContentType.Contains("json", StringComparison.OrdinalIgnoreCase);
            Func<string, string> escape = json
                ? value => JsonSerializer.Serialize(value)[1..^1]
                : Uri.EscapeDataString;
            request.Content = new StringContent(
                Fill(settings.Body, recipient, body, settings.SenderId, escape), Encoding.UTF8, settings.ContentType);
        }

        if (!string.IsNullOrWhiteSpace(settings.AuthorizationHeader))
            request.Headers.TryAddWithoutValidation("Authorization", settings.AuthorizationHeader);

        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("*/*"));

        using var response = await httpClientFactory.CreateClient(HttpClientName).SendAsync(request, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"The SMS gateway answered {(int)response.StatusCode}.");

        if (!string.IsNullOrEmpty(settings.SuccessMarker) && !content.Contains(settings.SuccessMarker, StringComparison.OrdinalIgnoreCase))
            throw new HttpRequestException("The SMS gateway did not confirm the message.");
    }

    private static string Fill(string template, string to, string message, string sender, Func<string, string> escape) =>
        template
            .Replace("{to}", escape(to), StringComparison.Ordinal)
            .Replace("{message}", escape(message), StringComparison.Ordinal)
            .Replace("{sender}", escape(sender), StringComparison.Ordinal);
}
