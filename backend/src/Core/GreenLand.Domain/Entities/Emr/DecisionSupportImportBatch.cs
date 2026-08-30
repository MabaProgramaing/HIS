using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// One load of the decision-support knowledge base (spec §61, §62).
///
/// The rule base is licensed content the hospital brings, and content has versions: this records
/// which file was loaded, by whom, in what mode, and how many rules it carried -- so "which
/// knowledge were we alerting from in March" has an answer. Rules point back at their batch, and
/// retiring a batch retires its rules together, which is how an old formulary year is switched off
/// when the new one is loaded. Batches are never deleted: a rule that once fired must keep the
/// provenance that explains it.
/// </summary>
public sealed class DecisionSupportImportBatch : AuditableEntity
{
    public string FileName { get; private set; } = null!;

    /// <summary>Where this content comes from -- publisher, formulary year, committee decision. Required: unsourced pharmacology is an opinion.</summary>
    public string Source { get; private set; } = null!;

    /// <summary>Merge added alongside what was active; Replace retired every previously active rule first.</summary>
    public string Mode { get; private set; } = null!;

    public Guid ImportedBy { get; private set; }

    public DateTimeOffset ImportedAt { get; private set; }

    public int InteractionCount { get; private set; }

    public int CrossReactivityCount { get; private set; }

    public int DoseRuleCount { get; private set; }

    public bool IsRetired { get; private set; }

    public DateTimeOffset? RetiredAt { get; private set; }

    private DecisionSupportImportBatch()
    {
    }

    public static DecisionSupportImportBatch Create(
        string fileName,
        string source,
        string mode,
        Guid importedBy,
        DateTimeOffset importedAt,
        int interactionCount,
        int crossReactivityCount,
        int doseRuleCount)
    {
        if (string.IsNullOrWhiteSpace(source))
            throw new ArgumentException("The content source is required.", nameof(source));

        if (importedBy == Guid.Empty)
            throw new ArgumentException("The importing user is required.", nameof(importedBy));

        return new DecisionSupportImportBatch
        {
            FileName = string.IsNullOrWhiteSpace(fileName) ? "unnamed" : fileName.Trim(),
            Source = source.Trim(),
            Mode = mode,
            ImportedBy = importedBy,
            ImportedAt = importedAt,
            InteractionCount = interactionCount,
            CrossReactivityCount = crossReactivityCount,
            DoseRuleCount = doseRuleCount,
        };
    }

    public void Retire(DateTimeOffset retiredAt)
    {
        if (IsRetired)
            throw new InvalidOperationException("This batch is already retired.");

        IsRetired = true;
        RetiredAt = retiredAt;
    }
}
