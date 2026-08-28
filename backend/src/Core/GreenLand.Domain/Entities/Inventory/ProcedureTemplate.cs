using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// Whether a template version is still being edited or is in force (spec §10.1). Published versions
/// are immutable: a procedure performed last month must still resolve to the protocol that was
/// actually in force then, which is impossible if the definition can be edited afterwards.
/// </summary>
public enum ProcedureTemplateVersionStatus
{
    Draft = 1,
    Published = 2,
    Superseded = 3,
}

/// <summary>What may be used in place of a line's item (spec §10.1).</summary>
public enum SubstitutePolicy
{
    /// <summary>No substitute: the named item or nothing.</summary>
    None = 1,

    /// <summary>Any item in the same category may stand in.</summary>
    SameCategory = 2,

    /// <summary>A substitute is allowed but a clinician must approve it.</summary>
    RequiresApproval = 3,
}

/// <summary>
/// The standard material list for a clinical procedure (spec §10.1, §11) — a medical bill of
/// materials. Inventory does not own procedures: <see cref="ProcedureCode"/> is a reference to the
/// EMR/OR catalogue, deliberately a plain string so this module never depends on that schema
/// (spec §3.3).
///
/// Versioning is the point of the aggregate. Protocols change, and a procedure performed under the
/// old one must keep resolving to it — for audit, for cost analysis, and for answering "what should
/// have been used" about a case from six months ago.
/// </summary>
public sealed class ProcedureTemplate : AuditableEntity
{
    public string ProcedureCode { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? ArabicName { get; private set; }

    /// <summary>Scopes the template to one department; null means it applies hospital-wide (spec §10.1).</summary>
    public Guid? DepartmentWarehouseId { get; private set; }

    public Guid? FacilityId { get; private set; }

    public bool IsActive { get; private set; } = true;

    public string? Notes { get; private set; }

    private readonly List<ProcedureTemplateVersion> _versions = [];

    public IReadOnlyCollection<ProcedureTemplateVersion> Versions => _versions.AsReadOnly();

    private ProcedureTemplate()
    {
    }

    public static ProcedureTemplate Create(
        string procedureCode,
        string name,
        string? arabicName = null,
        Guid? departmentWarehouseId = null,
        Guid? facilityId = null,
        string? notes = null)
    {
        if (string.IsNullOrWhiteSpace(procedureCode))
            throw new ArgumentException("Procedure code is required.", nameof(procedureCode));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));

        return new ProcedureTemplate
        {
            ProcedureCode = procedureCode.Trim(),
            Name = name.Trim(),
            ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim(),
            DepartmentWarehouseId = departmentWarehouseId,
            FacilityId = facilityId,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            IsActive = true,
        };
    }

    /// <summary>The version in force on a given date, or null when the protocol did not yet exist.</summary>
    public ProcedureTemplateVersion? VersionInForceOn(DateOnly date) =>
        _versions
            .Where(v => v.Status != ProcedureTemplateVersionStatus.Draft && v.EffectiveDate <= date)
            .OrderByDescending(v => v.EffectiveDate)
            .ThenByDescending(v => v.VersionNumber)
            .FirstOrDefault();

    public ProcedureTemplateVersion? CurrentVersion =>
        _versions
            .Where(v => v.Status == ProcedureTemplateVersionStatus.Published)
            .OrderByDescending(v => v.VersionNumber)
            .FirstOrDefault();

    /// <summary>
    /// Starts a new draft version. Only one draft at a time: two concurrent drafts of the same
    /// protocol would make "the next version" ambiguous.
    /// </summary>
    public ProcedureTemplateVersion AddVersion(DateOnly effectiveDate, string? changeSummary = null)
    {
        if (_versions.Any(v => v.Status == ProcedureTemplateVersionStatus.Draft))
            throw new InvalidOperationException("This template already has a draft version; publish or discard it first.");

        var versionNumber = _versions.Count == 0 ? 1 : _versions.Max(v => v.VersionNumber) + 1;
        var version = ProcedureTemplateVersion.Create(versionNumber, effectiveDate, changeSummary);

        _versions.Add(version);

        return version;
    }

    /// <summary>
    /// Publishes the draft and supersedes the version it replaces. A published version is frozen
    /// from here: the only way to change the protocol is a new version, so history stays intact.
    /// </summary>
    public void PublishVersion(int versionNumber)
    {
        var version = _versions.FirstOrDefault(v => v.VersionNumber == versionNumber)
                      ?? throw new InvalidOperationException("That version is not on this template.");

        if (version.Status != ProcedureTemplateVersionStatus.Draft)
            throw new InvalidOperationException($"Cannot publish a version in {version.Status} status.");

        if (version.Lines.Count == 0)
            throw new InvalidOperationException("A template version needs at least one line before it can be published.");

        foreach (var published in _versions.Where(v => v.Status == ProcedureTemplateVersionStatus.Published))
            published.Supersede();

        version.Publish();
    }

    public void Update(string name, string? arabicName, Guid? departmentWarehouseId, string? notes)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));

        Name = name.Trim();
        ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim();
        DepartmentWarehouseId = departmentWarehouseId;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    /// <summary>
    /// Announces that this procedure's materials have been held (spec §10.3). Raised from the
    /// aggregate so the event dispatches inside the same transaction as the reservations themselves —
    /// an announcement that outlived a rolled-back hold would be worse than none.
    /// </summary>
    public void RaiseMaterialsReserved(
        Guid? procedureReferenceId, Guid warehouseId, int reservedLineCount, decimal totalReservedQuantity) =>
        AddDomainEvent(new ProcedureMaterialsReservedDomainEvent(
            Id, ProcedureCode, procedureReferenceId, warehouseId, reservedLineCount, totalReservedQuantity));

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}

/// <summary>One version of a procedure's material list (spec §10.1).</summary>
public sealed class ProcedureTemplateVersion : AuditableEntity
{
    public Guid ProcedureTemplateId { get; private set; }

    public int VersionNumber { get; private set; }

    /// <summary>The date this protocol takes effect; a procedure is bound to whichever version covers its date.</summary>
    public DateOnly EffectiveDate { get; private set; }

    public ProcedureTemplateVersionStatus Status { get; private set; } = ProcedureTemplateVersionStatus.Draft;

    public DateTimeOffset? PublishedAt { get; private set; }

    public string? ChangeSummary { get; private set; }

    private readonly List<ProcedureBomLine> _lines = [];

    public IReadOnlyCollection<ProcedureBomLine> Lines => _lines.AsReadOnly();

    private ProcedureTemplateVersion()
    {
    }

    internal static ProcedureTemplateVersion Create(int versionNumber, DateOnly effectiveDate, string? changeSummary) =>
        new()
        {
            VersionNumber = versionNumber,
            EffectiveDate = effectiveDate,
            ChangeSummary = string.IsNullOrWhiteSpace(changeSummary) ? null : changeSummary.Trim(),
            Status = ProcedureTemplateVersionStatus.Draft,
        };

    public ProcedureBomLine AddLine(
        Guid itemId,
        decimal standardQuantity,
        Guid uomId,
        bool isMandatory = true,
        SubstitutePolicy substitutePolicy = SubstitutePolicy.None,
        decimal? minimumQuantity = null,
        decimal? maximumQuantity = null,
        Guid? logicalKitId = null,
        string? note = null)
    {
        if (Status != ProcedureTemplateVersionStatus.Draft)
            throw new InvalidOperationException("A published version cannot be edited; create a new version instead.");

        if (_lines.Any(l => l.ItemId == itemId))
            throw new InvalidOperationException("That item is already on this version; adjust the existing line instead.");

        var line = ProcedureBomLine.Create(
            itemId, standardQuantity, uomId, isMandatory, substitutePolicy,
            minimumQuantity, maximumQuantity, logicalKitId, note);

        _lines.Add(line);

        return line;
    }

    public void RemoveLine(Guid lineId)
    {
        if (Status != ProcedureTemplateVersionStatus.Draft)
            throw new InvalidOperationException("A published version cannot be edited; create a new version instead.");

        var line = _lines.FirstOrDefault(l => l.Id == lineId)
                   ?? throw new InvalidOperationException("That line is not on this version.");

        _lines.Remove(line);
    }

    internal void Publish()
    {
        Status = ProcedureTemplateVersionStatus.Published;
        PublishedAt = DateTimeOffset.UtcNow;
    }

    internal void Supersede() => Status = ProcedureTemplateVersionStatus.Superseded;
}

/// <summary>
/// One material a procedure is expected to consume (spec §10.1). Mandatory lines are what the
/// protocol requires; optional ones are used when the case calls for them, which is why demand
/// calculation reports them separately rather than treating every line as certain.
/// </summary>
public sealed class ProcedureBomLine : AuditableEntity
{
    public Guid ProcedureTemplateVersionId { get; private set; }

    public Guid ItemId { get; private set; }

    public decimal StandardQuantity { get; private set; }

    public Guid UomId { get; private set; }

    public bool IsMandatory { get; private set; }

    public SubstitutePolicy SubstitutePolicy { get; private set; }

    /// <summary>Clinically acceptable range around the standard quantity, when the protocol allows one.</summary>
    public decimal? MinimumQuantity { get; private set; }

    public decimal? MaximumQuantity { get; private set; }

    /// <summary>
    /// When set, this line is a kit: one line on the template that explodes into its components at
    /// demand-calculation and issue time (spec §11.1).
    /// </summary>
    public Guid? LogicalKitId { get; private set; }

    public string? Note { get; private set; }

    private ProcedureBomLine()
    {
    }

    internal static ProcedureBomLine Create(
        Guid itemId,
        decimal standardQuantity,
        Guid uomId,
        bool isMandatory,
        SubstitutePolicy substitutePolicy,
        decimal? minimumQuantity,
        decimal? maximumQuantity,
        Guid? logicalKitId,
        string? note)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (uomId == Guid.Empty)
            throw new ArgumentException("Unit of measure is required.", nameof(uomId));

        if (standardQuantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(standardQuantity), "Standard quantity must be positive.");

        if (minimumQuantity is < 0)
            throw new ArgumentOutOfRangeException(nameof(minimumQuantity), "Minimum quantity cannot be negative.");

        if (minimumQuantity is { } min && maximumQuantity is { } max && min > max)
            throw new ArgumentException("Minimum quantity cannot exceed the maximum.", nameof(minimumQuantity));

        if (maximumQuantity is { } ceiling && standardQuantity > ceiling)
            throw new ArgumentException("Standard quantity cannot exceed the maximum.", nameof(standardQuantity));

        if (minimumQuantity is { } floor && standardQuantity < floor)
            throw new ArgumentException("Standard quantity cannot be below the minimum.", nameof(standardQuantity));

        return new ProcedureBomLine
        {
            ItemId = itemId,
            StandardQuantity = standardQuantity,
            UomId = uomId,
            IsMandatory = isMandatory,
            SubstitutePolicy = substitutePolicy,
            MinimumQuantity = minimumQuantity,
            MaximumQuantity = maximumQuantity,
            LogicalKitId = logicalKitId,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
        };
    }
}
