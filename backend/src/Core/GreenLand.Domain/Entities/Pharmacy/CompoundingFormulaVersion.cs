using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// One immutable published recipe (spec §33). Only a published version may be used for production,
/// and once published nothing about what it contains or how it is made can change — a new version is
/// created instead. That is what lets a preparation made last year still explain itself.
///
/// The draft state is the only editable one, and it is the only one that cannot be produced from.
/// </summary>
public sealed class CompoundingFormulaVersion : AuditableEntity
{
    public Guid CompoundingFormulaId { get; private set; }

    public int Version { get; private set; }

    public FormulaVersionStatus Status { get; private set; }

    /// <summary>How the preparation is made, step by step. Genuine narrative — this is a procedure.</summary>
    public string Procedure { get; private set; } = null!;

    public decimal ExpectedYield { get; private set; }

    /// <summary>Acceptable variance from the expected yield, as a percentage (spec §33 "yield variance captured").</summary>
    public decimal? YieldTolerancePercent { get; private set; }

    public string? Packaging { get; private set; }

    /// <summary>Storage condition for the finished preparation ("storage-condition" catalog).</summary>
    public Guid? StorageConditionItemId { get; private set; }

    /// <summary>
    /// Beyond-use period in hours from preparation (spec §33, §34). Stored as a number rather than
    /// as prose, because the label's BUD date is computed from it.
    /// </summary>
    public int? BeyondUseHours { get; private set; }

    /// <summary>Where the BUD rule comes from — a monograph, a stability study, a pharmacy decision.</summary>
    public string? StabilityReference { get; private set; }

    /// <summary>Required equipment or work area, e.g. a laminar flow hood.</summary>
    public string? EquipmentNotes { get; private set; }

    public Guid? PublishedByUserId { get; private set; }

    public DateTimeOffset? PublishedAt { get; private set; }

    public DateTimeOffset? RetiredAt { get; private set; }

    private readonly List<CompoundingFormulaIngredient> _ingredients = [];

    /// <summary>Read-side navigation; ingredients are written by the application layer against their own set.</summary>
    public IReadOnlyCollection<CompoundingFormulaIngredient> Ingredients => _ingredients.AsReadOnly();

    private CompoundingFormulaVersion()
    {
    }

    public static CompoundingFormulaVersion CreateDraft(
        Guid compoundingFormulaId,
        int version,
        string procedure,
        decimal expectedYield,
        decimal? yieldTolerancePercent = null,
        string? packaging = null,
        Guid? storageConditionItemId = null,
        int? beyondUseHours = null,
        string? stabilityReference = null,
        string? equipmentNotes = null)
    {
        if (compoundingFormulaId == Guid.Empty)
            throw new ArgumentException("A formula is required.", nameof(compoundingFormulaId));

        if (version < 1)
            throw new ArgumentException("Version must be at least 1.", nameof(version));

        if (string.IsNullOrWhiteSpace(procedure))
            throw new ArgumentException("A procedure is required.", nameof(procedure));

        if (expectedYield <= 0)
            throw new ArgumentException("Expected yield must be greater than zero.", nameof(expectedYield));

        if (yieldTolerancePercent is < 0 or > 100)
            throw new ArgumentException("Yield tolerance must be between 0 and 100 percent.", nameof(yieldTolerancePercent));

        if (beyondUseHours is <= 0)
            throw new ArgumentException("A beyond-use period must be greater than zero hours.", nameof(beyondUseHours));

        return new CompoundingFormulaVersion
        {
            CompoundingFormulaId = compoundingFormulaId,
            Version = version,
            Status = FormulaVersionStatus.Draft,
            Procedure = procedure.Trim(),
            ExpectedYield = expectedYield,
            YieldTolerancePercent = yieldTolerancePercent,
            Packaging = Trimmed(packaging),
            StorageConditionItemId = storageConditionItemId,
            BeyondUseHours = beyondUseHours,
            StabilityReference = Trimmed(stabilityReference),
            EquipmentNotes = Trimmed(equipmentNotes),
        };
    }

    /// <summary>Edits the recipe. Refused once published — that is the whole point of publishing.</summary>
    public void UpdateDraft(
        string procedure,
        decimal expectedYield,
        decimal? yieldTolerancePercent,
        string? packaging,
        Guid? storageConditionItemId,
        int? beyondUseHours,
        string? stabilityReference,
        string? equipmentNotes)
    {
        if (Status is not FormulaVersionStatus.Draft)
            throw new InvalidOperationException($"A '{Status}' formula version is immutable. Create a new version instead.");

        if (string.IsNullOrWhiteSpace(procedure))
            throw new ArgumentException("A procedure is required.", nameof(procedure));

        if (expectedYield <= 0)
            throw new ArgumentException("Expected yield must be greater than zero.", nameof(expectedYield));

        Procedure = procedure.Trim();
        ExpectedYield = expectedYield;
        YieldTolerancePercent = yieldTolerancePercent;
        Packaging = Trimmed(packaging);
        StorageConditionItemId = storageConditionItemId;
        BeyondUseHours = beyondUseHours;
        StabilityReference = Trimmed(stabilityReference);
        EquipmentNotes = Trimmed(equipmentNotes);
    }

    /// <summary>
    /// Approves the version for production. <paramref name="hasIngredients"/> is supplied by the
    /// application layer, which holds them: a recipe with no ingredients is not a recipe.
    /// </summary>
    public void Publish(Guid publishedByUserId, DateTimeOffset publishedAt, bool hasIngredients)
    {
        if (Status is not FormulaVersionStatus.Draft)
            throw new InvalidOperationException($"A '{Status}' formula version cannot be published.");

        if (!hasIngredients)
            throw new InvalidOperationException("A formula version cannot be published without ingredients.");

        Status = FormulaVersionStatus.Published;
        PublishedByUserId = publishedByUserId;
        PublishedAt = publishedAt;
    }

    /// <summary>
    /// Withdraws the version from production. It is never deleted: preparations made from it still
    /// have to resolve what they were made from (spec §33).
    /// </summary>
    public void Retire(DateTimeOffset retiredAt)
    {
        if (Status is not FormulaVersionStatus.Published)
            throw new InvalidOperationException($"A '{Status}' formula version cannot be retired.");

        Status = FormulaVersionStatus.Retired;
        RetiredAt = retiredAt;
    }

    public bool IsProducible => Status is FormulaVersionStatus.Published;

    /// <summary>
    /// Whether an actual yield falls inside the version's tolerance. With no tolerance set, any yield
    /// is accepted and the variance is simply recorded -- the spec asks for it to be captured, not for
    /// the system to invent a limit.
    /// </summary>
    public bool IsYieldWithinTolerance(decimal actualYield)
    {
        if (YieldTolerancePercent is not { } tolerance)
            return true;

        var allowed = ExpectedYield * tolerance / 100m;

        return Math.Abs(actualYield - ExpectedYield) <= allowed;
    }

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
