using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.ClinicalReference;

/// <summary>
/// Shared pieces of "entered in error" for observations (vital signs, assessments): the coded reason
/// catalog and the errors. A withdrawn observation stays in the chart, struck through, and stops counting.
/// </summary>
public static class EnteredInError
{
    public const string ReasonCatalog = "reason-entered-in-error";

    public static Error NotFound(string entity, Guid id) => Error.NotFound($"{entity}.NotFound", $"{entity} '{id}' was not found.");

    public static Error AlreadyWithdrawn(string message) => Error.Conflict("Observation.EnteredInError", message);
}
