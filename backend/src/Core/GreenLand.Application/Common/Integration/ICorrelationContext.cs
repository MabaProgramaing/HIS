namespace GreenLand.Application.Common.Integration;

/// <summary>
/// The correlation identifier for the current request/operation (spec §3.3 stable correlation
/// model, §4.1). Sourced from the inbound <c>X-Correlation-Id</c> header when present, otherwise a
/// fresh id per operation. Threaded onto every integration event so one business process spanning
/// modules can be reconstructed end to end (spec §45 "preserve CorrelationId across documents/events").
/// </summary>
public interface ICorrelationContext
{
    Guid CorrelationId { get; }

    /// <summary>The id of the command/message that caused the current operation, when known (spec §4.1 CausationId).</summary>
    Guid? CausationId { get; }
}
