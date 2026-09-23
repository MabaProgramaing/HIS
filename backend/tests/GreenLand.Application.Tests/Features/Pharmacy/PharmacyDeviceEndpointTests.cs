using System.Net;
using GreenLand.Application.Features.Pharmacy.Devices;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Infrastructure.Services;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// A device endpoint is a URL this server can actually call, and one it cannot is refused politely rather
/// than thrown past a method designed not to throw (HIS-166).
///
/// <para>
/// The only validation on a device endpoint anywhere in the application was <c>MaximumLength(500)</c>, and
/// the adapter's own guard was <c>Uri.TryCreate(..., UriKind.Absolute, ...)</c> — scheme-agnostic. So
/// <c>file://</c>, <c>ftp://</c> and <c>ws://</c> passed both gates, and <c>HttpClient.SendAsync</c> raises
/// <see cref="NotSupportedException"/> on all three: <b>an exception out of a method whose whole contract is
/// to return <c>Rejected</c></b>, from a device somebody saved months earlier.
/// </para>
/// </summary>
public class PharmacyDeviceEndpointTests
{
    private readonly RegisterPharmacyDeviceCommandValidator _validator = new();

    // ---- The save path ------------------------------------------------------------------------------

    [Theory]
    [InlineData("file:///c:/spool/labels")]
    [InlineData("ftp://cabinet-3.hospital.local/commands")]
    [InlineData("ws://cabinet-3.hospital.local/socket")]
    public void ADeviceSavedWithANonHttpScheme_IsRefusedAtSaveTime(string endpoint)
    {
        var result = _validator.Validate(CommandWith(endpoint));

        Assert.False(result.IsValid);

        var failure = Assert.Single(
            result.Errors, e => e.PropertyName == nameof(RegisterPharmacyDeviceCommand.Endpoint));

        // The message names the scheme it was given, because "invalid endpoint" against a 500-character
        // field tells whoever typed it nothing about which part is wrong.
        Assert.Contains("http or https", failure.ErrorMessage);
        Assert.Contains("cannot be dispatched to", failure.ErrorMessage);
    }

    [Theory]
    [InlineData("cabinet-3.hospital.local/commands", "full absolute URL")]
    [InlineData("/commands", "full absolute URL")]
    [InlineData("http://pharmacy:hunter2@cabinet-3.hospital.local/commands", "username or password")]
    public void AnEndpointThatIsNotAUsableUrl_IsRefusedWithTheReason(string endpoint, string expected)
    {
        var result = _validator.Validate(CommandWith(endpoint));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.ErrorMessage.Contains(expected));
    }

    [Theory]
    [InlineData("http://cabinet-3.hospital.local/commands")]
    [InlineData("https://cabinet-3.hospital.local:8443/commands")]
    [InlineData("http://10.4.2.17/commands")]
    [InlineData("http://localhost:9100/print")]
    public void AnEndpointOnTheHOSPITALSOwnNetwork_IsAccepted(string endpoint)
    {
        // THE decision this task had to get right, and where HIS differs from its siblings. A sibling project
        // refuses internal hosts because its webhook targets belong to customers, so a private address there
        // is server-side request forgery. Here the targets ARE dispensing cabinets, label printers and
        // carousels on the hospital's own network -- a private-range deny-list would refuse the primary use
        // case and allow only the exotic one. The allow-list is the device registry itself: a row exists
        // because somebody holding pharmacy:devices:govern created it.
        Assert.True(_validator.Validate(CommandWith(endpoint)).IsValid);
    }

    [Fact]
    public void ADeviceWithNoEndpointAtAll_IsStillValid()
    {
        // A simulator has none, and the adapter says so at dispatch time rather than the registry refusing
        // to record the device. Tightening this would have broken the existing device tests, which is how
        // I know it is load-bearing rather than incidental.
        Assert.True(_validator.Validate(CommandWith(null)).IsValid);
        Assert.True(_validator.Validate(CommandWith("   ")).IsValid);
    }

    [Fact]
    public void AnEndpointOverTheLengthLimit_IsRefusedByTheSharedRuleAndTheLengthRule()
    {
        var endpoint = "https://cabinet.hospital.local/" + new string('a', PharmacyDeviceEndpoint.MaxLength);

        Assert.False(_validator.Validate(CommandWith(endpoint)).IsValid);
        Assert.False(PharmacyDeviceEndpoint.TryParse(endpoint, out _, out _));
    }

    // ---- The dispatch path, which must not throw whatever it is handed ------------------------------

    [Theory]
    [InlineData("file:///c:/spool/labels")]
    [InlineData("ftp://cabinet-3.hospital.local/commands")]
    [InlineData("ws://cabinet-3.hospital.local/socket")]
    [InlineData("not a url at all")]
    [InlineData(null)]
    public async Task AnEndpointThatSomehowReachesTheAdapter_YieldsRejectedAndNeverThrows(string? endpoint)
    {
        // The save path refuses these now, so reaching the adapter means a row saved before that gate, a
        // restore, or a direct database edit -- which is exactly why the adapter checks again rather than
        // trusting the validator ran.
        var logger = new CapturingLogger<HttpPharmacyDeviceAdapter>();

        // An HttpClient that throws if it is ever used: the point is that the guard refuses before the send.
        var adapter = new HttpPharmacyDeviceAdapter(new HttpClient(new ThrowingHandler()), logger);

        var result = await adapter.SendAsync(DispatchTo(endpoint), CancellationToken.None);

        Assert.False(result.Accepted);
        Assert.NotNull(result.Error);

        // And the reason reaches the log with the correlation key, so the refusal is findable.
        var warning = Assert.Single(logger.Entries, e => e.Level == LogLevel.Warning);
        Assert.Contains("DISP-166", warning.Message);
    }

    [Fact]
    public async Task AnUnreachableDevice_IsRejectedWithoutLeakingHostPortOrSocketDetail()
    {
        // The second defect. Rejected(ex.Message) returned HttpRequestException's text verbatim, which
        // carries the resolved host, the port and the socket error -- internal network topology, written onto
        // the command row and shown to whoever asked for a label.
        var logger = new CapturingLogger<HttpPharmacyDeviceAdapter>();

        var handler = new ThrowingHandler(new HttpRequestException(
            "Connection refused (cabinet-3.hospital.local:9100)",
            new Exception("socket error 10061"),
            HttpStatusCode.ServiceUnavailable));

        var adapter = new HttpPharmacyDeviceAdapter(new HttpClient(handler), logger);

        var result = await adapter.SendAsync(
            DispatchTo("http://cabinet-3.hospital.local:9100/commands"), CancellationToken.None);

        Assert.False(result.Accepted);

        // What the caller gets.
        Assert.DoesNotContain("cabinet-3.hospital.local", result.Error);
        Assert.DoesNotContain("9100", result.Error);
        Assert.DoesNotContain("10061", result.Error);
        Assert.Contains("DISP-166", result.Error);

        // What the engineer gets.
        var warning = Assert.Single(logger.Entries, e => e.Level == LogLevel.Warning);
        Assert.Contains("cabinet-3.hospital.local", warning.Message);
        Assert.Contains("DISP-166", warning.Message);
    }

    [Fact]
    public async Task ANotSupportedExceptionFromTheHttpClient_IsCaughtRatherThanThrown()
    {
        // The exception type the old catch missed, asserted directly rather than inferred: even if a future
        // change lets an unusable scheme past the guard, this method still cannot throw.
        var adapter = new HttpPharmacyDeviceAdapter(
            new HttpClient(new ThrowingHandler(new NotSupportedException("The ftp scheme is not supported."))),
            new CapturingLogger<HttpPharmacyDeviceAdapter>());

        var result = await adapter.SendAsync(
            DispatchTo("http://cabinet-3.hospital.local/commands"), CancellationToken.None);

        Assert.False(result.Accepted);
        Assert.Contains("could not be reached", result.Error);
    }

    [Fact]
    public async Task AReachableDeviceStillWorks_AndTheRejectionForABadStatusStillSaysWhichStatus()
    {
        // The other half: a status-code rejection carries the status, which is not network detail and is the
        // one thing a person reading the command row actually needs -- refused, or never arrived.
        var logger = new CapturingLogger<HttpPharmacyDeviceAdapter>();

        var ok = new HttpPharmacyDeviceAdapter(
            new HttpClient(new StubHandler(HttpStatusCode.OK, "DEV-REF-1")), logger);

        var accepted = await ok.SendAsync(
            DispatchTo("http://cabinet-3.hospital.local/commands"), CancellationToken.None);

        Assert.True(accepted.Accepted);
        Assert.Equal("DEV-REF-1", accepted.DeviceReference);
        Assert.Empty(logger.Entries);

        var refused = new HttpPharmacyDeviceAdapter(
            new HttpClient(new StubHandler(HttpStatusCode.Conflict)), new CapturingLogger<HttpPharmacyDeviceAdapter>());

        var rejection = await refused.SendAsync(
            DispatchTo("http://cabinet-3.hospital.local/commands"), CancellationToken.None);

        Assert.False(rejection.Accepted);
        Assert.Contains("409", rejection.Error);
    }

    // ---- Helpers ------------------------------------------------------------------------------------

    private static RegisterPharmacyDeviceCommand CommandWith(string? endpoint) =>
        new(null, "CAB3", "Cabinet 3", PharmacyDeviceKind.AutomatedDispensingCabinet,
            PharmacyDeviceTransport.Http, endpoint);

    private static PharmacyDeviceDispatch DispatchTo(string? endpoint) =>
        new(Guid.NewGuid(), "CAB3", PharmacyDeviceKind.AutomatedDispensingCabinet,
            endpoint, "PrintLabel", "^XA^FO^XZ", "DISP-166");

    private sealed class ThrowingHandler(Exception? exception = null) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw exception ?? new InvalidOperationException(
                "The adapter sent a request it should have refused before sending.");
    }

    private sealed class StubHandler(HttpStatusCode status, string? deviceReference = null) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage(status);

            if (deviceReference is not null)
                response.Headers.TryAddWithoutValidation("X-Device-Reference", deviceReference);

            return Task.FromResult(response);
        }
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }
}
