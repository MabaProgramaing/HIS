namespace GreenLand.Application.Common.Interfaces;

/// <summary>
/// Generates gapless, sequential document numbers per document type per calendar year, e.g.
/// "PO-2026-000123". Backed by an atomic UPDATE...RETURNING against DocumentSequence so concurrent
/// callers for the same key never observe or hand out the same number -- see
/// GreenLand.Persistence.DocumentNumberGenerator for the exact mechanism and its guarantees.
/// </summary>
public interface IDocumentNumberGenerator
{
    /// <summary>The shared counter and the default format — what every caller had before.</summary>
    Task<string> GenerateAsync(string documentTypeKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Numbers this document against one facility's own counter and format.
    /// </summary>
    /// <param name="facilityId">
    /// Null falls back to the shared counter. An overload rather than an optional parameter, because
    /// twenty-odd existing call sites pass the cancellation token positionally.
    /// </param>
    Task<string> GenerateAsync(
        string documentTypeKey, Guid? facilityId, CancellationToken cancellationToken = default);}
