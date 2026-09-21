using GreenLand.Domain.Entities.Pharmacy;

namespace GreenLand.Application.Features.Pharmacy.Labels;

// ---- Rendering a label from its template (spec §26; HIS-103) ------------------------------------
//
// HIS-081 built the template and HIS-081's own LOG said what was wrong with it: "a configured
// template validates and audits, it does not change what prints". The dispense label query returned
// every field it could find and left the screen to decide. So a pharmacy could turn the counselling
// line off and watch it keep printing.
//
// This is the missing half: the template decides which blocks exist, in which language order, and
// the renderer refuses to produce a label whose class demands a block the template does not carry.

/// <summary>What one block of a label says, already in the template's language order.</summary>
public sealed record RenderedLabelBlockDto(LabelBlock Block, IReadOnlyList<string> Lines);

/// <summary>
/// The values a label can draw on. Deliberately a flat record rather than the dispense DTO: the
/// renderer is a pure function over facts, which is what makes the Arabic-first proofs assertions
/// about text rather than about a database.
/// </summary>
public sealed record LabelContent(
    string PatientName,
    string? PatientMrn,
    string? PatientNameAr,
    string MedicationName,
    string? MedicationNameAr,
    string? StrengthDisplay,
    string? DoseFormName,
    string? DoseFormNameAr,
    decimal Quantity,
    string? DoseInstruction,
    string? FrequencyInstruction,
    string? RouteDisplay,
    string? Instructions,
    string? LotNumber,
    DateOnly? ExpiryDate,
    DateTimeOffset? BeyondUseDate,
    bool RequiresRefrigeration,
    bool IsHazardous,
    string PharmacyLocationName,
    string? CounselingLine,
    string LabelSerial);

/// <summary>Why a label could not be rendered, or null when it could.</summary>
public sealed record LabelRenderProblem(PharmacyLabelClass LabelClass, IReadOnlyList<LabelBlock> MissingMandatoryBlocks);

/// <summary>
/// Turns a template plus the facts into the blocks that will print (spec §26; HIS-103).
///
/// Pure, so the Arabic-first and mandatory-block rules can be proved as text rather than through a
/// printer driver. Rendering to a bitmap still belongs to whatever driver talks to the hardware —
/// what this settles is <em>what is on the label</em>, which is the part a pharmacist is responsible for.
/// </summary>
public static class PharmacyLabelRenderer
{
    /// <summary>
    /// The blocks a label carries when no pharmacy template is configured for its class. Everything
    /// the data supports, which is the behaviour the dispense label query had before HIS-103 — named
    /// here as a fallback so it is a decision rather than an accident.
    /// </summary>
    public static IReadOnlyCollection<LabelBlock> FallbackBlocks => Enum.GetValues<LabelBlock>();

    /// <summary>
    /// Whether this template may print a label of its class. A template that omits a mandatory block
    /// cannot: <see cref="PharmacyLabelTemplate.Update"/> refuses to save one, but a row written
    /// before that rule existed, or a class whose mandatory set has since grown, would slip through —
    /// and a hazardous label with no warning is exactly the thing the class exists to guarantee.
    /// </summary>
    public static LabelRenderProblem? Check(PharmacyLabelTemplate template)
    {
        var carried = template.Blocks().ToHashSet();

        var missing = PharmacyLabelTemplate.MandatoryBlocks(template.LabelClass)
            .Where(b => !carried.Contains(b))
            .ToList();

        return missing.Count == 0 ? null : new LabelRenderProblem(template.LabelClass, missing);
    }

    /// <summary>Renders through a template. Call <see cref="Check"/> first; this assumes it passed.</summary>
    public static IReadOnlyList<RenderedLabelBlockDto> Render(PharmacyLabelTemplate template, LabelContent content) =>
        Render(template.Blocks(), template.LanguageOrder, content);

    /// <summary>Renders with no template: every block the data supports, English first.</summary>
    public static IReadOnlyList<RenderedLabelBlockDto> RenderFallback(LabelContent content) =>
        Render(FallbackBlocks, LabelLanguageOrder.EnglishFirst, content);

    private static IReadOnlyList<RenderedLabelBlockDto> Render(
        IReadOnlyCollection<LabelBlock> blocks, LabelLanguageOrder order, LabelContent content)
    {
        var rendered = new List<RenderedLabelBlockDto>();

        // Enum order rather than the template's, so two labels of the same class always read in the
        // same sequence however the switches were toggled.
        foreach (var block in Enum.GetValues<LabelBlock>())
        {
            if (!blocks.Contains(block))
                continue;

            var lines = Lines(block, order, content);

            // A block with nothing to say is left off rather than printed empty: a "Lot:" with no lot
            // beside it reads as a missing lot, which is worse than no line at all.
            if (lines.Count > 0)
                rendered.Add(new RenderedLabelBlockDto(block, lines));
        }

        return rendered;
    }

    private static IReadOnlyList<string> Lines(LabelBlock block, LabelLanguageOrder order, LabelContent c) =>
        block switch
        {
            LabelBlock.PatientIdentifiers => Bilingual(order, c.PatientName, c.PatientNameAr)
                .Concat(string.IsNullOrWhiteSpace(c.PatientMrn) ? [] : new[] { $"MRN: {c.PatientMrn}" })
                .ToList(),

            LabelBlock.Barcode => [c.LabelSerial],

            LabelBlock.LotAndExpiry => LotAndExpiry(c),

            LabelBlock.BeyondUseDate => c.BeyondUseDate is { } bud
                ? [$"Use by: {bud:yyyy-MM-dd HH:mm}"]
                : [],

            LabelBlock.StorageLine => c.RequiresRefrigeration
                ? Bilingual(order, "Store at 2-8 °C", "يُحفظ بين ٢ و٨ درجات مئوية")
                : Bilingual(order, "Store below 25 °C", "يُحفظ دون ٢٥ درجة مئوية"),

            // The one block whose absence is the harm, so it is never conditional on the data being
            // tidy: a template that carries it on a hazardous label prints it.
            LabelBlock.HazardWarning => c.IsHazardous
                ? Bilingual(order, "CYTOTOXIC - handle with care", "مادة سامة للخلايا - تُتداول بحذر")
                : [],

            LabelBlock.PharmacyIdentity => [c.PharmacyLocationName],

            LabelBlock.Directions => Directions(order, c),

            LabelBlock.CounselingLine => string.IsNullOrWhiteSpace(c.CounselingLine)
                ? []
                : [c.CounselingLine],

            _ => [],
        };

    private static List<string> LotAndExpiry(LabelContent c)
    {
        var lines = new List<string>();

        if (!string.IsNullOrWhiteSpace(c.LotNumber))
            lines.Add($"Lot: {c.LotNumber}");

        if (c.ExpiryDate is { } expiry)
            lines.Add($"Exp: {expiry:yyyy-MM}");

        return lines;
    }

    private static List<string> Directions(LabelLanguageOrder order, LabelContent c)
    {
        var lines = new List<string>();

        var medicine = string.Join(" ", new[] { c.MedicationName, c.StrengthDisplay, c.DoseFormName }
            .Where(part => !string.IsNullOrWhiteSpace(part)));

        var medicineAr = string.IsNullOrWhiteSpace(c.MedicationNameAr)
            ? null
            : string.Join(" ", new[] { c.MedicationNameAr, c.StrengthDisplay, c.DoseFormNameAr }
                .Where(part => !string.IsNullOrWhiteSpace(part)));

        lines.AddRange(Bilingual(order, medicine, medicineAr));

        var dose = string.Join(" ", new[] { c.DoseInstruction, c.FrequencyInstruction, c.RouteDisplay }
            .Where(part => !string.IsNullOrWhiteSpace(part)));

        if (!string.IsNullOrWhiteSpace(dose))
            lines.Add(dose);

        if (!string.IsNullOrWhiteSpace(c.Instructions))
            lines.Add(c.Instructions);

        lines.Add($"Qty: {c.Quantity:0.####}");

        return lines;
    }

    /// <summary>
    /// The two languages in the template's order. Which one leads is a facility decision and a
    /// legibility one — the language a nurse reads first is the one they act on.
    /// </summary>
    private static List<string> Bilingual(LabelLanguageOrder order, string? en, string? ar)
    {
        var lines = new List<string>();

        if (order is LabelLanguageOrder.ArabicFirst)
        {
            if (!string.IsNullOrWhiteSpace(ar)) lines.Add(ar);
            if (!string.IsNullOrWhiteSpace(en)) lines.Add(en);
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(en)) lines.Add(en);
            if (!string.IsNullOrWhiteSpace(ar)) lines.Add(ar);
        }

        return lines;
    }
}
