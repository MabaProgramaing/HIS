using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// A record that one bundled reference dataset — a terminology release, a growth standard, a
/// scoring table — has been loaded into this database, at which version and from where.
///
/// Two jobs. First, it makes loading cheap to repeat: the seeders run on every API start, and
/// checking one marker row beats reading a hundred thousand codes back out to find nothing to do.
/// Second, and more importantly, it is the provenance record. A hospital that later licenses WHO
/// ICD-10 or a national drug dictionary needs to know exactly what is already in the catalog and
/// where it came from before it replaces it, and a clinician looking at a percentile curve is
/// entitled to know which standard drew it. Reference data without provenance is folklore.
///
/// A load is superseded, never deleted, so the history of what this database has believed stays
/// readable — the same discipline <see cref="DecisionSupportImportBatch"/> applies to rules.
/// </summary>
public sealed class ReferenceDatasetLoad : AuditableEntity
{
    /// <summary>Stable identifier for the dataset, e.g. "icd10cm", "cvx", "who-growth-standards".</summary>
    public string DatasetCode { get; private set; } = null!;

    /// <summary>The publisher's own release identifier, e.g. "FY2026", "2006". Loading a new version supersedes the old.</summary>
    public string Version { get; private set; } = null!;

    /// <summary>Who published it and under what terms, in words a person can check.</summary>
    public string Source { get; private set; } = null!;

    public int RowsLoaded { get; private set; }

    public int RowsSkipped { get; private set; }

    public DateTimeOffset LoadedAt { get; private set; }

    public bool IsCurrent { get; private set; }

    private ReferenceDatasetLoad()
    {
    }

    public static ReferenceDatasetLoad Create(
        string datasetCode,
        string version,
        string source,
        int rowsLoaded,
        int rowsSkipped,
        DateTimeOffset loadedAt)
    {
        if (string.IsNullOrWhiteSpace(datasetCode))
            throw new ArgumentException("Dataset code is required.", nameof(datasetCode));

        if (string.IsNullOrWhiteSpace(version))
            throw new ArgumentException("Dataset version is required.", nameof(version));

        if (string.IsNullOrWhiteSpace(source))
            throw new ArgumentException("A dataset must record where it came from.", nameof(source));

        if (rowsLoaded < 0 || rowsSkipped < 0)
            throw new ArgumentException("Row counts cannot be negative.", nameof(rowsLoaded));

        return new ReferenceDatasetLoad
        {
            DatasetCode = datasetCode.Trim().ToLowerInvariant(),
            Version = version.Trim(),
            Source = source.Trim(),
            RowsLoaded = rowsLoaded,
            RowsSkipped = rowsSkipped,
            LoadedAt = loadedAt,
            IsCurrent = true,
        };
    }

    public void Supersede() => IsCurrent = false;
}
