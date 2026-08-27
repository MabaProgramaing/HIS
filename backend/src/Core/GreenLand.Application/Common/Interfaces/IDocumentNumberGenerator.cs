namespace GreenLand.Application.Common.Interfaces;

/// <summary>
/// Generates gapless, sequential document numbers per document type per calendar year, e.g.
/// "PO-2026-000123". Backed by an atomic UPDATE...RETURNING against DocumentSequence so concurrent
/// callers for the same key never observe or hand out the same number -- see
/// GreenLand.Persistence.DocumentNumberGenerator for the exact mechanism and its guarantees.
/// </summary>
public interface IDocumentNumberGenerator
{
    Task<string> GenerateAsync(string documentTypeKey, CancellationToken cancellationToken = default);
}
