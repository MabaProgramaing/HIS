using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// What kind of label this is (spec §26). The class is not decoration: it decides which fields the
/// label must carry, and how hard a barcode mismatch stops the person scanning it.
/// </summary>
public enum PharmacyLabelClass
{
    /// <summary>One dose for one patient on a ward round.</summary>
    InpatientUnitDose = 1,

    /// <summary>A supply the patient takes home, so it has to carry directions they can read.</summary>
    OutpatientPrescription = 2,

    /// <summary>Made in the pharmacy from a formula: it needs a beyond-use date, because nobody else knows it.</summary>
    Compounded = 3,

    /// <summary>An admixture hanging on a pump: the additive, the diluent, the rate and the beyond-use date.</summary>
    IvAdmixture = 4,

    /// <summary>Cytotoxic or otherwise hazardous: the warning is the point of the label.</summary>
    Hazardous = 5,

    /// <summary>Broken down from a bulk pack, so it carries the pharmacy's own identity as the packer.</summary>
    Repackaged = 6,

    /// <summary>A controlled drug: identifiers and a scannable code, because every unit is accounted for.</summary>
    Controlled = 7,
}

/// <summary>Which language leads on a bilingual label (spec §26).</summary>
public enum LabelLanguageOrder
{
    EnglishFirst = 1,
    ArabicFirst = 2,
}

/// <summary>
/// How hard a barcode mismatch stops the person holding the scanner (spec §26).
///
/// A low-risk mismatch is a warning because the alternative — blocking every scan of a paracetamol
/// label that came off the wrong printer — teaches people to ignore the screen. A high-risk mismatch
/// is a hard stop because the product class is one where the wrong unit is a serious harm, and no
/// workflow convenience is worth that.
/// </summary>
public enum LabelMismatchRisk
{
    /// <summary>Warn and let the person decide.</summary>
    Low = 1,

    /// <summary>Stop. Controlled, high-alert and hazardous products are always here.</summary>
    High = 2,
}

/// <summary>
/// A label layout for one class of label, optionally per facility (spec §26).
///
/// It stores which blocks a label carries, at what size and in which language order — not a rendered
/// image. Rendering belongs to whatever driver talks to the printer; baking a bitmap here would
/// freeze the layout against every printer the hospital ever buys, which is the same reason
/// Inventory's own <see cref="Inventory.LabelTemplate"/> stays declarative.
///
/// The mandatory set per class is enforced here rather than left to a form: a compounded label
/// without a beyond-use date, or a hazardous one without its warning, is not a formatting preference.
/// </summary>
public sealed class PharmacyLabelTemplate : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? NameAr { get; private set; }

    public PharmacyLabelClass LabelClass { get; private set; }

    /// <summary>Null = the enterprise template for this class, used by every facility without its own.</summary>
    public Guid? FacilityId { get; private set; }

    public decimal WidthMm { get; private set; }

    public decimal HeightMm { get; private set; }

    public LabelLanguageOrder LanguageOrder { get; private set; }

    // ---- The blocks ------------------------------------------------------------------------------

    public bool IncludePatientIdentifiers { get; private set; }

    public bool IncludeBarcode { get; private set; }

    public bool IncludeLotAndExpiry { get; private set; }

    public bool IncludeBeyondUseDate { get; private set; }

    /// <summary>The storage line -- "keep refrigerated", "protect from light" (HIS-080's rules).</summary>
    public bool IncludeStorageLine { get; private set; }

    public bool IncludeHazardWarning { get; private set; }

    /// <summary>The pharmacy's own name and contact: who made this, if the patient has to ask.</summary>
    public bool IncludePharmacyIdentity { get; private set; }

    public bool IncludeDirections { get; private set; }

    public bool IncludeCounselingLine { get; private set; }

    /// <summary>The template used when nothing else is chosen for this class.</summary>
    public bool IsDefault { get; private set; }

    public bool IsActive { get; private set; }

    private PharmacyLabelTemplate()
    {
    }

    public static PharmacyLabelTemplate Create(
        string code,
        string nameEn,
        PharmacyLabelClass labelClass,
        decimal widthMm,
        decimal heightMm,
        Guid? facilityId = null,
        string? nameAr = null,
        LabelLanguageOrder languageOrder = LabelLanguageOrder.EnglishFirst,
        bool isDefault = false)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("A code is required.", nameof(code));

        if (!Enum.IsDefined(labelClass))
            throw new ArgumentException("Unknown label class.", nameof(labelClass));

        var template = new PharmacyLabelTemplate
        {
            Code = code.Trim().ToUpperInvariant(),
            LabelClass = labelClass,
            FacilityId = facilityId,
            IsDefault = isDefault,
            IsActive = true,
        };

        // Start from the mandatory set for the class; a template can add blocks, never drop these.
        foreach (var block in MandatoryBlocks(labelClass))
            template.SetBlock(block, true);

        template.Update(nameEn, nameAr, widthMm, heightMm, languageOrder, template.Blocks());

        return template;
    }

    public void Update(
        string nameEn,
        string? nameAr,
        decimal widthMm,
        decimal heightMm,
        LabelLanguageOrder languageOrder,
        IReadOnlyCollection<LabelBlock> blocks)
    {
        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("A name is required.", nameof(nameEn));

        if (widthMm is <= 0 or > 300 || heightMm is <= 0 or > 300)
            throw new ArgumentOutOfRangeException(nameof(widthMm), "Label dimensions are between 0 and 300 mm.");

        if (!Enum.IsDefined(languageOrder))
            throw new ArgumentException("Unknown language order.", nameof(languageOrder));

        var missing = MandatoryBlocks(LabelClass).Where(b => !blocks.Contains(b)).ToList();

        if (missing.Count > 0)
        {
            throw new InvalidOperationException(
                $"A {LabelClass} label must carry {string.Join(", ", missing)}; that is what the class means, not a preference.");
        }

        NameEn = nameEn.Trim();
        NameAr = string.IsNullOrWhiteSpace(nameAr) ? null : nameAr.Trim();
        WidthMm = widthMm;
        HeightMm = heightMm;
        LanguageOrder = languageOrder;

        foreach (var block in Enum.GetValues<LabelBlock>())
            SetBlock(block, blocks.Contains(block));
    }

    public void MakeDefault() => IsDefault = true;

    public void ClearDefault() => IsDefault = false;

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    /// <summary>The blocks this template currently carries.</summary>
    public IReadOnlyCollection<LabelBlock> Blocks()
    {
        var blocks = new List<LabelBlock>();

        if (IncludePatientIdentifiers) blocks.Add(LabelBlock.PatientIdentifiers);
        if (IncludeBarcode) blocks.Add(LabelBlock.Barcode);
        if (IncludeLotAndExpiry) blocks.Add(LabelBlock.LotAndExpiry);
        if (IncludeBeyondUseDate) blocks.Add(LabelBlock.BeyondUseDate);
        if (IncludeStorageLine) blocks.Add(LabelBlock.StorageLine);
        if (IncludeHazardWarning) blocks.Add(LabelBlock.HazardWarning);
        if (IncludePharmacyIdentity) blocks.Add(LabelBlock.PharmacyIdentity);
        if (IncludeDirections) blocks.Add(LabelBlock.Directions);
        if (IncludeCounselingLine) blocks.Add(LabelBlock.CounselingLine);

        return blocks;
    }

    private void SetBlock(LabelBlock block, bool on)
    {
        switch (block)
        {
            case LabelBlock.PatientIdentifiers: IncludePatientIdentifiers = on; break;
            case LabelBlock.Barcode: IncludeBarcode = on; break;
            case LabelBlock.LotAndExpiry: IncludeLotAndExpiry = on; break;
            case LabelBlock.BeyondUseDate: IncludeBeyondUseDate = on; break;
            case LabelBlock.StorageLine: IncludeStorageLine = on; break;
            case LabelBlock.HazardWarning: IncludeHazardWarning = on; break;
            case LabelBlock.PharmacyIdentity: IncludePharmacyIdentity = on; break;
            case LabelBlock.Directions: IncludeDirections = on; break;
            case LabelBlock.CounselingLine: IncludeCounselingLine = on; break;
            default: throw new ArgumentException("Unknown label block.", nameof(block));
        }
    }

    /// <summary>
    /// What each class must carry (spec §26). Every class identifies the patient and carries a
    /// scannable code, because a label nobody can verify against the order is the failure this whole
    /// area exists to prevent; the rest is what makes that class of label different.
    /// </summary>
    public static IReadOnlyCollection<LabelBlock> MandatoryBlocks(PharmacyLabelClass labelClass) =>
        labelClass switch
        {
            PharmacyLabelClass.InpatientUnitDose =>
                [LabelBlock.PatientIdentifiers, LabelBlock.Barcode, LabelBlock.LotAndExpiry],

            PharmacyLabelClass.OutpatientPrescription =>
                [LabelBlock.PatientIdentifiers, LabelBlock.Barcode, LabelBlock.Directions, LabelBlock.PharmacyIdentity],

            // Nobody outside the pharmacy knows when a compounded preparation stops being usable.
            PharmacyLabelClass.Compounded =>
                [LabelBlock.PatientIdentifiers, LabelBlock.Barcode, LabelBlock.BeyondUseDate, LabelBlock.PharmacyIdentity, LabelBlock.StorageLine],

            PharmacyLabelClass.IvAdmixture =>
                [LabelBlock.PatientIdentifiers, LabelBlock.Barcode, LabelBlock.BeyondUseDate, LabelBlock.Directions, LabelBlock.StorageLine],

            PharmacyLabelClass.Hazardous =>
                [LabelBlock.PatientIdentifiers, LabelBlock.Barcode, LabelBlock.HazardWarning, LabelBlock.StorageLine],

            PharmacyLabelClass.Repackaged =>
                [LabelBlock.Barcode, LabelBlock.LotAndExpiry, LabelBlock.PharmacyIdentity],

            PharmacyLabelClass.Controlled =>
                [LabelBlock.PatientIdentifiers, LabelBlock.Barcode, LabelBlock.LotAndExpiry],

            _ => [LabelBlock.PatientIdentifiers, LabelBlock.Barcode],
        };

    /// <summary>
    /// How hard a mismatch stops the scanner for this class. Controlled, hazardous and IV admixtures
    /// are always a hard stop; so is anything the medication itself flags as high-alert, which the
    /// caller passes in because that is a property of the drug, not of the label.
    /// </summary>
    public static LabelMismatchRisk MismatchRisk(PharmacyLabelClass labelClass, bool isHighAlert) =>
        isHighAlert
        || labelClass is PharmacyLabelClass.Controlled or PharmacyLabelClass.Hazardous or PharmacyLabelClass.IvAdmixture
            ? LabelMismatchRisk.High
            : LabelMismatchRisk.Low;

    /// <summary>A reprint of these classes needs a coded reason (spec §26): the label is part of the custody record.</summary>
    public static bool ReprintNeedsReason(PharmacyLabelClass labelClass, bool isHighAlert) =>
        isHighAlert || labelClass is PharmacyLabelClass.Controlled or PharmacyLabelClass.Hazardous;
}

/// <summary>One toggleable block on a label (spec §26).</summary>
public enum LabelBlock
{
    PatientIdentifiers = 1,
    Barcode = 2,
    LotAndExpiry = 3,
    BeyondUseDate = 4,
    StorageLine = 5,
    HazardWarning = 6,
    PharmacyIdentity = 7,
    Directions = 8,
    CounselingLine = 9,
}
