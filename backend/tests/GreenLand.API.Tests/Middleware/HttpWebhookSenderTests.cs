using System.Net;
using System.Net.Sockets;
using System.Text;
using GreenLand.API.Services;
using GreenLand.Application.Features.Integrations.Webhooks;
using Microsoft.Extensions.Options;

namespace GreenLand.API.Tests.Middleware;

/// <summary>
/// The real outbound call. The address it connects to is checked after the name is resolved, so a hostname that
/// points at the private network is refused however innocent the URL looked when it was saved, and a redirect is
/// never followed to somewhere the original address could not have gone.
/// </summary>
public class HttpWebhookSenderTests
{
    private sealed class Factory(bool allowLocalTargets) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            ConnectCallback = (context, ct) => HttpWebhookSender.ConnectAsync(context, allowLocalTargets, ct),
        });
    }

    /// <summary>Answers each connection with a fixed raw HTTP response and records what it was sent.</summary>
    private sealed class TinyServer : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _stop = new();

        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

        public List<string> Received { get; } = [];

        public TinyServer(string rawResponse)
        {
            _listener.Start();

            _ = Task.Run(async () =>
            {
                while (!_stop.IsCancellationRequested)
                {
                    try
                    {
                        using var client = await _listener.AcceptTcpClientAsync(_stop.Token);
                        var stream = client.GetStream();
                        var buffer = new byte[16 * 1024];
                        var read = await stream.ReadAsync(buffer, _stop.Token);
                        Received.Add(Encoding.UTF8.GetString(buffer, 0, read));
                        await stream.WriteAsync(Encoding.ASCII.GetBytes(rawResponse), _stop.Token);
                    }
                    catch
                    {
                        // The test is over, or the client hung up.
                    }
                }
            });
        }

        public void Dispose()
        {
            _stop.Cancel();
            _listener.Stop();
        }
    }

    private static WebhookRequest Request(string url) => new(url, "{\"a\":1}", new Dictionary<string, string>
    {
        ["X-Webhook-Id"] = "evt-1",
        ["X-Webhook-Signature"] = "v1=abc",
    });

    private static HttpWebhookSender Sender(bool allowLocalTargets, int timeoutSeconds = 5) =>
        new(new Factory(allowLocalTargets), Options.Create(new WebhookOptions { AllowLocalTargets = allowLocalTargets, RequestTimeoutSeconds = timeoutSeconds }));

    [Fact]
    public async Task APrivateAddress_IsNeverConnectedTo_UnlessTheDevelopmentSwitchIsOn()
    {
        using var server = new TinyServer("HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");

        var refused = await Sender(allowLocalTargets: false).SendAsync(Request($"http://127.0.0.1:{server.Port}/hook"), CancellationToken.None);

        Assert.False(refused.Succeeded);
        Assert.Contains("not allowed", refused.Error);
        Assert.Empty(server.Received);
    }

    [Fact]
    public async Task ALocalReceiver_IsReachable_WhenTheDevelopmentSwitchIsOn_AndGetsTheBodyAndHeaders()
    {
        using var server = new TinyServer("HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");

        var result = await Sender(allowLocalTargets: true).SendAsync(Request($"http://127.0.0.1:{server.Port}/hook"), CancellationToken.None);

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(200, result.StatusCode);

        var received = Assert.Single(server.Received);
        Assert.StartsWith("POST /hook", received);
        Assert.Contains("{\"a\":1}", received);
        Assert.Contains("X-Webhook-Id: evt-1", received);
        Assert.Contains("X-Webhook-Signature: v1=abc", received);
        Assert.Contains("application/json", received);
        Assert.Contains("GreenLand-Webhooks", received);
    }

    [Theory]
    [InlineData(500)]
    [InlineData(404)]
    [InlineData(410)]
    public async Task ANon2xxAnswer_IsAFailureCarryingTheStatus(int status)
    {
        using var server = new TinyServer($"HTTP/1.1 {status} X\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");

        var result = await Sender(allowLocalTargets: true).SendAsync(Request($"http://127.0.0.1:{server.Port}/hook"), CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal(status, result.StatusCode);
    }

    /// <summary>A public address must not be able to bounce the request onto the private network.</summary>
    [Fact]
    public async Task ARedirect_IsNotFollowed_AndCountsAsAFailure()
    {
        using var target = new TinyServer("HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
        using var redirector = new TinyServer(
            $"HTTP/1.1 302 Found\r\nLocation: http://127.0.0.1:{target.Port}/internal\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");

        var result = await Sender(allowLocalTargets: true).SendAsync(Request($"http://127.0.0.1:{redirector.Port}/hook"), CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal(302, result.StatusCode);
        Assert.Contains("redirects are not followed", result.Error);
        Assert.Empty(target.Received);
    }

    [Fact]
    public async Task ASlowReceiver_TimesOut_AsAFailure_NotAnException()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();

        try
        {
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;

            // Accepts the connection but never answers.
            var result = await Sender(allowLocalTargets: true, timeoutSeconds: 1).SendAsync(Request($"http://127.0.0.1:{port}/hook"), CancellationToken.None);

            Assert.False(result.Succeeded);
            Assert.Null(result.StatusCode);
            Assert.Contains("did not answer in time", result.Error);
        }
        finally
        {
            listener.Stop();
        }
    }

    [Fact]
    public async Task AnUnreachablePort_IsAFailure_NotAnException()
    {
        var free = new TcpListener(IPAddress.Loopback, 0);
        free.Start();
        var port = ((IPEndPoint)free.LocalEndpoint).Port;
        free.Stop();

        var result = await Sender(allowLocalTargets: true).SendAsync(Request($"http://127.0.0.1:{port}/hook"), CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Null(result.StatusCode);
    }

    [Fact]
    public async Task CancellingTheWorker_IsNotSwallowedAsAFailedDelivery()
    {
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Sender(allowLocalTargets: true).SendAsync(Request("http://127.0.0.1:1/hook"), cancelled.Token));
    }
}
