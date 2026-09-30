using System.Text;
using GreenLand.Application.Features.Pharmacy.Devices;
using GreenLand.Domain.Entities.Pharmacy;
using Microsoft.Extensions.Logging;

namespace GreenLand.Infrastructure.Services;

// An adapter does not have to live in the Application layer. This one is here because it needs a
// pooled HttpClient, which is infrastructure's business -- and because being in a different assembly
// from the contract is exactly what a vendor integration will be (HIS-115, spec §43).

/// <summary>
/// POSTs the payload to the endpoint the device or its middleware exposes (spec §43).
///
/// <para>
/// A 2xx means the device took it. Anything else is a rejection carrying the status, because a
/// person reading the command row needs to know whether it was refused or never arrived. The body,
/// the content type and the authentication are the vendor's concern — a site whose middleware wants
/// a bearer token writes its own adapter rather than bending this one.
/// </para>
///
/// <para>
/// <b>This method's contract is that it does not throw</b> — a dispatch that cannot be made is a
/// <see cref="DeviceDispatchResult.Rejected"/>, recorded against the command row. Two things broke that
/// (HIS-166). The endpoint guard was scheme-agnostic, so a device saved with <c>file://</c> reached
/// <c>HttpClient.SendAsync</c>, which raises <see cref="NotSupportedException"/> — <em>not</em> one of the two
/// exception types this method caught. And the rejection text was <c>ex.Message</c> verbatim, which for an
/// <see cref="HttpRequestException"/> carries the resolved host, the port and the socket error: internal
/// network topology, returned to whoever asked the device to print a label.
/// </para>
///
/// <para>
/// So the rejection now says what happened and carries the correlation key, while the detail goes to the log.
/// <b>The engineer reading the log gets the message; the caller gets the key that finds it.</b>
/// </para>
/// </summary>
public sealed class HttpPharmacyDeviceAdapter(HttpClient httpClient, ILogger<HttpPharmacyDeviceAdapter> logger)
    : IPharmacyDeviceAdapter
{
    public PharmacyDeviceTransport Transport => PharmacyDeviceTransport.Http;

    public async Task<DeviceDispatchResult> SendAsync(PharmacyDeviceDispatch dispatch, CancellationToken cancellationToken)
    {
        // Applied here as well as in the validator, deliberately: an endpoint can reach this method from a
        // row saved before that validation existed, from a restore, or from a direct database edit. The rule
        // is shared so the two cannot disagree; the check is repeated so this one does not depend on the other
        // having run.
        if (!PharmacyDeviceEndpoint.TryParse(dispatch.Endpoint, out var uri, out var endpointError))
        {
            logger.LogWarning(
                "Device {DeviceCode} has an unusable endpoint and command {CorrelationKey} was not sent: {Reason}",
                dispatch.DeviceCode, dispatch.CorrelationKey, endpointError);

            return DeviceDispatchResult.Rejected(endpointError!);
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, uri)
            {
                Content = new StringContent(dispatch.Payload, Encoding.UTF8, "application/octet-stream"),
            };

            // The key travels with the request so a device that supports idempotency can use it, and
            // so an engineer reading the device's own log can match it to the row here.
            request.Headers.TryAddWithoutValidation("X-Command-Type", dispatch.CommandType);
            request.Headers.TryAddWithoutValidation("X-Correlation-Key", dispatch.CorrelationKey);

            using var response = await httpClient.SendAsync(request, cancellationToken);

            if (!response.IsSuccessStatusCode)
                return DeviceDispatchResult.Rejected($"The device answered {(int)response.StatusCode} {response.ReasonPhrase}.");

            var reference = response.Headers.TryGetValues("X-Device-Reference", out var values)
                ? values.FirstOrDefault()
                : null;

            return DeviceDispatchResult.Ok(reference);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException
            or NotSupportedException or UriFormatException)
        {
            // NotSupportedException and UriFormatException are belt-and-braces: the endpoint guard above
            // should already have refused anything that raises them, and if one still gets through, the
            // contract that this method does not throw matters more than being right about which guard missed.
            logger.LogWarning(
                ex,
                "Could not reach device {DeviceCode} at {Endpoint} for command {CorrelationKey}.",
                dispatch.DeviceCode, dispatch.Endpoint, dispatch.CorrelationKey);

            // Generic on purpose. ex.Message here carries the resolved host, the port and the socket error --
            // internal network topology, in a string that is stored on the command row and shown to whoever
            // asked for the dispatch. The correlation key is what turns the log line above into the answer.
            return DeviceDispatchResult.Rejected(
                $"The device could not be reached. Reference {dispatch.CorrelationKey} for the details.");
        }
    }
}
