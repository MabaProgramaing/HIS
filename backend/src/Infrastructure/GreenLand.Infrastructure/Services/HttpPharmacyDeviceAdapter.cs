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
/// </summary>
public sealed class HttpPharmacyDeviceAdapter(HttpClient httpClient, ILogger<HttpPharmacyDeviceAdapter> logger)
    : IPharmacyDeviceAdapter
{
    public PharmacyDeviceTransport Transport => PharmacyDeviceTransport.Http;

    public async Task<DeviceDispatchResult> SendAsync(PharmacyDeviceDispatch dispatch, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(dispatch.Endpoint) || !Uri.TryCreate(dispatch.Endpoint, UriKind.Absolute, out var uri))
            return DeviceDispatchResult.Rejected("This device has no usable endpoint configured.");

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
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Could not reach device {DeviceCode} at {Endpoint}.", dispatch.DeviceCode, dispatch.Endpoint);

            return DeviceDispatchResult.Rejected(ex.Message);
        }
    }
}
