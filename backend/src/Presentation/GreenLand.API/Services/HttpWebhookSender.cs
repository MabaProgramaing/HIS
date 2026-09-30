using System.Net;
using System.Net.Sockets;
using System.Text;
using GreenLand.Application.Features.Integrations.Webhooks;
using Microsoft.Extensions.Options;

namespace GreenLand.API.Services;

/// <summary>
/// Makes the outbound call for a webhook delivery. It runs from inside the network, so the address it actually
/// connects to is checked here -- after the name has been resolved, not before -- and a name that turns out to
/// resolve to loopback, the private network or a cloud metadata endpoint is refused (server-side request
/// forgery). Redirects are not followed: a public address must not be able to bounce the request to a private one.
/// </summary>
public sealed class HttpWebhookSender(IHttpClientFactory httpClientFactory, IOptions<WebhookOptions> options) : IWebhookSender
{
    public const string ClientName = "webhooks";

    public async Task<WebhookSendResult> SendAsync(WebhookRequest request, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(options.Value.RequestTimeoutSeconds, 1, 60)));

        using var message = new HttpRequestMessage(HttpMethod.Post, request.Url)
        {
            Content = new StringContent(request.Body, Encoding.UTF8, "application/json"),
        };

        message.Headers.UserAgent.ParseAdd("GreenLand-Webhooks/1");

        foreach (var (name, value) in request.Headers)
            message.Headers.TryAddWithoutValidation(name, value);

        try
        {
            using var response = await httpClientFactory.CreateClient(ClientName)
                .SendAsync(message, HttpCompletionOption.ResponseHeadersRead, timeout.Token);

            var status = (int)response.StatusCode;

            if (response.IsSuccessStatusCode)
                return WebhookSendResult.Ok(status);

            return WebhookSendResult.Failed(status, status is >= 300 and < 400
                ? $"HTTP {status}: redirects are not followed."
                : $"HTTP {status}");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return WebhookSendResult.Failed(null, "The receiver did not answer in time.");
        }
        catch (HttpRequestException exception) when (exception.InnerException is WebhookAddressNotAllowedException)
        {
            return WebhookSendResult.Failed(null, "The address is not allowed (private or reserved).");
        }
        catch (HttpRequestException exception)
        {
            return WebhookSendResult.Failed(null, $"Could not reach the receiver ({exception.HttpRequestError}).");
        }
    }

    /// <summary>Resolves the host and connects only to an address that passes <see cref="WebhookUrlPolicy.IsPublicAddress"/>.</summary>
    public static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, bool allowLocalTargets, CancellationToken cancellationToken)
    {
        var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, cancellationToken);

        var usable = allowLocalTargets ? addresses : addresses.Where(WebhookUrlPolicy.IsPublicAddress).ToArray();

        if (usable.Length == 0)
            throw new WebhookAddressNotAllowedException();

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };

        try
        {
            await socket.ConnectAsync(usable, context.DnsEndPoint.Port, cancellationToken);

            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}

public sealed class WebhookAddressNotAllowedException : Exception
{
    public WebhookAddressNotAllowedException() : base("The webhook address resolves to a private or reserved network.")
    {
    }
}
