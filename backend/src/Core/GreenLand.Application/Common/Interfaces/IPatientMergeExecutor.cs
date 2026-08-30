namespace GreenLand.Application.Common.Interfaces;

/// <summary>
/// Moves every clinical record from one patient chart to another (spec §3). Implemented in
/// Persistence, where the EF model is visible; discovery is by model metadata so new clinical
/// domains merge correctly without registration.
/// </summary>
public interface IPatientMergeExecutor
{
    /// <returns>Rows moved per record type -- the receipt the merge request keeps.</returns>
    Task<IReadOnlyDictionary<string, int>> MoveClinicalRecordsAsync(
        Guid sourcePatientId, Guid targetPatientId, CancellationToken cancellationToken);
}
