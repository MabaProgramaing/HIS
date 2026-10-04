# Integrating a pharmacy device

*Spec §43. Written for the engineer wiring up a label printer, a dispensing cabinet or a carousel.*

## The one rule

**Dispatched is not done.** A command the adapter handed over is a command in flight — the printer
may be out of labels, the cabinet may have refused the drawer. Only an *acknowledgement* means the
device did the thing, and the reconciliation sweep exists to stop "sent" quietly becoming "fine".

Everything below follows from that.

## What you implement

One interface, in `GreenLand.Application.Features.Pharmacy.Devices`:

```csharp
public interface IPharmacyDeviceAdapter
{
    PharmacyDeviceTransport Transport { get; }

    Task<DeviceDispatchResult> SendAsync(PharmacyDeviceDispatch dispatch, CancellationToken cancellationToken);
}
```

`PharmacyDeviceDispatch` gives you the device's code and kind, its configured `Endpoint`, the command
verb, the payload, and the caller's `CorrelationKey`. `DeviceDispatchResult` is `Ok(deviceReference)`
or `Rejected(error)`.

**Return `Ok` when the device took the request, not when it finished the job.** If your transport
cannot tell the difference — and most cannot — return `Ok` and let the acknowledgement decide. An
adapter that reports success for a job it has not seen finish defeats the whole design.

## What the contract deliberately does not specify

The payload. ZPL for one printer, a proprietary XML for another, a JSON envelope for a carousel's
middleware — that is the vendor's business and this system does not guess at it. `Payload` is an
opaque string and `CommandType` is free text, because the verbs are the vendor's too.

The same goes for `PharmacyDevice.VendorName`: free text, never an enum, for exactly the reason
HR's `BiometricDevice` gives. The moment a manufacturer becomes an enum member, integrating the next
one becomes a code change.

## Registering it

```csharp
services.AddScoped<IPharmacyDeviceAdapter, MyVendorAdapter>();
```

The dispatcher resolves adapters by `Transport`, so register exactly one per transport. **Your
adapter does not have to live in the Application layer** — `HttpPharmacyDeviceAdapter` lives in
`GreenLand.Infrastructure` because it needs a pooled `HttpClient`, and being in a different assembly
from its contract is the point rather than an accident.

Then register the device row (`POST /pharmacy/devices`, `pharmacy:devices:govern`) with a matching
`Transport`, its `Endpoint`, and an `AcknowledgementTimeoutSeconds` that reflects how long that
machine actually takes. A label printer answers in seconds; a carousel picking a tote does not.

## The three reference implementations

| Adapter | Transport | What it does |
|---|---|---|
| `FileDropPharmacyDeviceAdapter` | `FileDrop` | Writes the payload into the configured directory, named by correlation key. The oldest integration there is and still the commonest. |
| `HttpPharmacyDeviceAdapter` | `Http` | POSTs the payload, with `X-Command-Type` and `X-Correlation-Key` headers. A 2xx means taken; anything else is a rejection carrying the status. |
| `SimulatorPharmacyDeviceAdapter` | `Simulator` | Keeps what it was sent so a test can assert on it. **It does not acknowledge** — that is the device's own act, and a simulator that answered for it would hide the failure this contract exists to expose. |

The HTTP adapter does not carry authentication. A site whose middleware wants a bearer token writes
its own adapter rather than bending that one; that is a five-line class, which is the whole point of
the seam.

## Sending

```
POST /pharmacy/devices/{id}/commands
{ "commandType": "PrintLabel", "payload": "...", "correlationKey": "DISPENSE-1234-LABEL-1" }
```

**Choose a correlation key that is stable across your own retries.** It is unique per device and
enforced by a database index, so the same key twice returns the first command rather than making a
second one — a user pressing the button twice must not print two labels. Derive it from the thing
you are printing, never from a timestamp or a new GUID.

## Being told it worked

```
POST /pharmacy/devices/{id}/commands/acknowledge
{ "correlationKey": "DISPENSE-1234-LABEL-1", "deviceReference": "JOB-42" }
```

On `pharmacy:devices:acknowledge`, which is meant for the integration account rather than a person.

Acknowledging twice is accepted and the first one stands — a device that answers twice is being
careful, not wrong. **Acknowledging after a timeout is also accepted**, because the machine may
simply have been slow, and a record that still said "timed out" would send somebody to look at a job
that had already finished.

## Reconciliation

```
POST /pharmacy/devices/commands/reconcile
```

Run it on a schedule. Every dispatched command whose device window has closed without an
acknowledgement becomes `TimedOut` — deliberately **not** `Failed`, because the label may well have
printed and what is actually true is that nobody knows. `GET /pharmacy/devices/commands?needingAttentionOnly=true`
is the list a person works through.

## Permissions

| Code | For |
|---|---|
| `pharmacy:devices:read` | See the registry and what has been sent |
| `pharmacy:devices:dispatch` | Send a command; run the reconciliation |
| `pharmacy:devices:acknowledge` | Confirm a command was carried out — the integration account |
| `pharmacy:devices:govern` | Register a device, point it at an endpoint, set its window |

## Testing your adapter

`PharmacyDeviceTests` is the template. It exercises the real `FileDropPharmacyDeviceAdapter` against
a scratch directory, and the simulator everywhere else. Per the repo's standing rule, no test starts
a server or talks to a real machine.
