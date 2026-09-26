using System.Globalization;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Pharmacy.Labels;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Dispensing;

// ---- Dispense labels (spec §26, HIS-053) ---------------------------------------------------------
//
// DispenseLine already carries everything a label needs; what was missing was a render-ready read of
// it and a code the ward can scan back. The label is JSON: which fields, in which template size. The
// browser prints it. A printer driver or a label engine can take the same JSON later without a
// second read model.

/// <summary>The template a sheet renders with: size and symbology only, which is all the print view needs.</summary>
public sealed record DispenseLabelTemplateDto(
    Guid Id,
    string Code,
    string Name,
    string? ArabicName,
    decimal WidthMm,
    decimal HeightMm,
    LabelSymbology Symbology,
    bool IsDefault);

/// <param name="Gs1ElementString">Human-readable form, AIs in parentheses: <c>(01)…(17)…(10)…(21)…</c>.</param>
/// <param name="Gs1Payload">What the DataMatrix encodes: the same AIs with FNC1 (GS, 0x1D) after each variable-length value.</param>
/// <param name="LabelSerial">The AI 21 value: dispense number and line ordinal, which is what a scan resolves by.</param>
public sealed record DispenseLabelDto(
    Guid DispenseId,
    string DispenseNumber,
    Guid DispenseLineId,
    int LineOrdinal,
    string LabelSerial,
    Guid PatientId,
    string PatientName,
    string? PatientMrn,
    string MedicationGenericName,
    string? MedicationGenericNameAr,
    string? StrengthDisplay,
    string? DoseFormName,
    string? DoseFormNameAr,
    string BrandName,
    string? BrandNameAr,
    string? DoseInstruction,
    string? FrequencyInstruction,
    string? RouteDisplay,
    string? Instructions,
    decimal Quantity,
    string? LotNumber,
    DateOnly? ExpiryDate,
    DateTimeOffset? BeyondUseDate,
    bool IsHighAlert,
    bool IsLookAlikeSoundAlike,
    bool IsControlled,
    bool RequiresRefrigeration,
    bool IsSubstitution,
    string PharmacyLocationName,
    DateTimeOffset? DispensedAt,
    string? Gtin,
    string Gs1ElementString,
    string Gs1Payload,
    /// <summary>Derived from the medicine and where it is going, never chosen by whoever prints (spec §26).</summary>
    PharmacyLabelClass LabelClass,
    /// <summary>The pharmacy template this rendered through; null when none is configured for the class.</summary>
    Guid? PharmacyTemplateId,
    string? PharmacyTemplateCode,
    LabelLanguageOrder LanguageOrder,
    /// <summary>True when no pharmacy template exists for the class and every block was rendered.</summary>
    bool UsedFallback,
    /// <summary>What will actually print, in order, already in the template's language order.</summary>
    IReadOnlyList<RenderedLabelBlockDto> Blocks);

public sealed record DispenseLabelSheetDto(
    DispenseLabelTemplateDto Template,
    IReadOnlyList<DispenseLabelTemplateDto> Templates,
    IReadOnlyList<DispenseLabelDto> Labels);

/// <summary>
/// Composes the GS1 element string for a dispense label and reads it back.
///
/// <c>(01)</c> GTIN when the product or item has one, <c>(17)</c> expiry as YYMMDD, <c>(10)</c> lot,
/// and <c>(21)</c> the label serial. The serial is not the dispense line's GUID: AI 21 allows twenty
/// characters and a GUID needs thirty-two in any encoding that round-trips, so a scanner that follows
/// the GS1 general specifications would truncate it. <c>DISP-2026-000123/02</c> -- the dispense
/// number, which is already unique, and the line's ordinal -- fits, reads on the label, and resolves
/// to exactly one line. Fixed-length AIs come first so no separator is needed after them; the lot
/// is followed by a separator because the serial follows it.
/// </summary>
public static class DispenseLabelGs1
{
    private const char GroupSeparator = (char)0x1D;

    /// <summary>
    /// AI 01 is always fourteen digits, and always a real GS1 key: a GTIN whose check digit does not
    /// hold is left off the label rather than encoded, because a scanner that verifies check digits
    /// (every serious one) would refuse the whole code and the serial with it.
    /// </summary>
    public static string? Gtin14(string? gtin) => Gs1CheckDigit.NormaliseGtin(gtin);

    public static string Serial(string dispenseNumber, int lineOrdinal) =>
        $"{dispenseNumber}/{lineOrdinal.ToString("00", CultureInfo.InvariantCulture)}";

    /// <summary>
    /// With a GTIN: <c>(01)(17)(10)(21)</c>. Without one there is nothing GS1 lets the expiry, lot or
    /// serial attach to, so the label carries the serial alone as company-internal <c>(91)</c>; the lot
    /// and expiry are still printed as text, and the scan resolves by the serial either way.
    /// </summary>
    public static (string ElementString, string Payload) Compose(string? gtin, string? lotNumber, DateOnly? expiryDate, string serial)
    {
        var elements = new System.Text.StringBuilder();
        var payload = new System.Text.StringBuilder();

        if (Gtin14(gtin) is not { } padded)
        {
            elements.Append("(91)").Append(serial);
            payload.Append("91").Append(serial);
            return (elements.ToString(), payload.ToString());
        }

        elements.Append("(01)").Append(padded);
        payload.Append("01").Append(padded);

        if (expiryDate is { } expiry)
        {
            var yymmdd = expiry.ToString("yyMMdd", CultureInfo.InvariantCulture);
            elements.Append("(17)").Append(yymmdd);
            payload.Append("17").Append(yymmdd);
        }

        if (!string.IsNullOrWhiteSpace(lotNumber))
        {
            var lot = lotNumber.Trim();
            elements.Append("(10)").Append(lot);
            payload.Append("10").Append(lot).Append(GroupSeparator);
        }

        elements.Append("(21)").Append(serial);
        payload.Append("21").Append(serial);

        return (elements.ToString(), payload.ToString());
    }

    /// <summary>The dispense number and line ordinal a label serial names; null when it is not one of ours.</summary>
    public static (string DispenseNumber, int LineOrdinal)? ReadSerial(string? serial)
    {
        if (string.IsNullOrWhiteSpace(serial))
            return null;

        var slash = serial.LastIndexOf('/');

        if (slash <= 0 || slash == serial.Length - 1)
            return null;

        return int.TryParse(serial[(slash + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var ordinal) && ordinal > 0
            ? (serial[..slash], ordinal)
            : null;
    }
}

/// <summary>
/// The order dispense lines take on a label sheet: by the id's canonical text, which is the same in
/// .NET, PostgreSQL and SQLite (Guid.CompareTo is not -- it compares the fields as integers).
/// </summary>
public sealed class LineOrder : IComparer<Guid>
{
    public static readonly LineOrder Instance = new();

    public int Compare(Guid x, Guid y) => string.CompareOrdinal(x.ToString("N"), y.ToString("N"));
}

public sealed record GetDispenseLabelsQuery(Guid DispenseId, IReadOnlyList<Guid>? LineIds = null, Guid? TemplateId = null)
    : IQuery<Result<DispenseLabelSheetDto>>, IRequirePermission
{
    public const string LabelPermission = "pharmacy:dispense:label";

    public string PermissionCode => LabelPermission;
}

/// <summary>
/// Reads the labels for a dispense (spec §26).
///
/// Two templates are in play and they own different things (HIS-103). Inventory's
/// <c>LabelTemplate</c> owns the <em>stock</em>: the label's geometry and its symbology, because that
/// table also prints shelf labels and is what the printer is configured against. Pharmacy's
/// <see cref="PharmacyLabelTemplate"/> owns the <em>content</em>: which blocks a label of this class
/// carries and which language leads. They are not merged, because a shelf label has no patient and a
/// patient label has no bin location.
/// </summary>
public sealed class GetDispenseLabelsQueryHandler(
    IApplicationDbContext dbContext, IPharmacyLabelTemplateResolver labelTemplates)
    : IRequestHandler<GetDispenseLabelsQuery, Result<DispenseLabelSheetDto>>
{
    public async Task<Result<DispenseLabelSheetDto>> Handle(GetDispenseLabelsQuery request, CancellationToken cancellationToken)
    {
        var templates = await dbContext.LabelTemplates.AsNoTracking()
            .Where(t => t.IsActive && t.Purpose == LabelPurpose.PatientLabel)
            .OrderByDescending(t => t.IsDefault).ThenBy(t => t.Code)
            .Select(t => new DispenseLabelTemplateDto(t.Id, t.Code, t.Name, t.ArabicName, t.WidthMm, t.HeightMm, t.Symbology, t.IsDefault))
            .ToListAsync(cancellationToken);

        if (templates.Count == 0)
            return Result.Failure<DispenseLabelSheetDto>(Error.NotFound("LabelTemplate.NoDispenseTemplate", "No active dispense label template is configured."));

        var template = request.TemplateId is { } templateId
            ? templates.FirstOrDefault(t => t.Id == templateId)
            : templates[0];

        if (template is null)
            return Result.Failure<DispenseLabelSheetDto>(Error.NotFound("LabelTemplate.NotFound", "The requested label template does not exist or is not a dispense template."));

        var dispense = await dbContext.Dispenses.AsNoTracking()
            .Where(d => d.Id == request.DispenseId)
            .Select(d => new { d.Id, d.Number, d.PharmacyOrderId, d.PatientId, d.PharmacyLocationId, d.FinalizedAt })
            .FirstOrDefaultAsync(cancellationToken);

        if (dispense is null)
            return Result.Failure<DispenseLabelSheetDto>(Error.NotFound("Dispense.NotFound", "The dispense does not exist."));

        var patient = await dbContext.Patients.AsNoTracking()
            .Where(p => p.Id == dispense.PatientId)
            .Select(p => new { p.Mrn, p.Name.FirstName, p.Name.LastName })
            .FirstOrDefaultAsync(cancellationToken);

        var order = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => o.Id == dispense.PharmacyOrderId)
            .Select(o => new { o.DoseDisplay, o.FrequencyDisplay, o.Route, o.Instructions })
            .FirstOrDefaultAsync(cancellationToken);

        var locationName = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.Id == dispense.PharmacyLocationId)
            .Select(l => l.NameEn)
            .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        // A compounded item's beyond-use date lives on the released preparation for the same order, and
        // this takes the latest one.
        //
        // Ordered by PREPARED-AT since HIS-188, not by id. The comment this replaces was right that
        // UUIDv7 is time-ordered and that SQLite cannot ORDER BY the timestamp -- but the resolution is
        // one MILLISECOND, and two preparations released for the same order inside one millisecond have
        // no defined relative order. Where that ordering renders a list it is cosmetic; here it picks the
        // BEYOND-USE DATE PRINTED ON A MEDICATION LABEL, so the wrong row is a wrong expiry on a dose.
        //
        // Sorted in memory, which is the same answer the line ordering below already uses in this file:
        // the candidate set is the released preparations of one order.
        var beyondUseDate = (await dbContext.CompoundedPreparations.AsNoTracking()
            .Where(p => p.Status == PreparationStatus.Released
                        && dbContext.CompoundingOrders.Any(o => o.Id == p.CompoundingOrderId && o.PharmacyOrderId == dispense.PharmacyOrderId))
            .Select(p => new { p.PreparedAt, p.BeyondUseDate })
            .ToListAsync(cancellationToken))
            .OrderByDescending(p => p.PreparedAt)
            .Select(p => p.BeyondUseDate)
            .FirstOrDefault();

        // Every line, in a stable order, so the ordinal on the label is the same each time it is printed.
        // Ordered here by the id's text: .NET compares GUID fields, the databases compare bytes, and the
        // two disagree, so the ordinal is decided in one place (LineOrder) for the print and the scan.
        var lines = (await dbContext.DispenseLines.AsNoTracking()
            .Where(l => l.DispenseId == dispense.Id)
            .Select(l => new
            {
                l.Id,
                l.MedicationConceptId,
                l.MedicationProductId,
                l.InventoryItemId,
                l.Quantity,
                l.LotNumber,
                l.ExpiryDate,
                IsSubstitution = l.SubstitutedForMedicationConceptId != null,
                Concept = dbContext.MedicationConcepts.Where(c => c.Id == l.MedicationConceptId)
                    .Select(c => new
                    {
                        c.GenericNameEn,
                        c.GenericNameAr,
                        c.StrengthDisplay,
                        c.IsHighAlert,
                        c.IsHazardous,
                        IsLasa = c.LasaGroupItemId != null,
                        c.IsControlled,
                        c.RequiresRefrigeration,
                        DoseForm = dbContext.ClinicalCatalogItems.Where(i => i.Id == c.DoseFormItemId).Select(i => i.NameEn).FirstOrDefault(),
                        DoseFormAr = dbContext.ClinicalCatalogItems.Where(i => i.Id == c.DoseFormItemId).Select(i => i.NameAr).FirstOrDefault(),
                    })
                    .FirstOrDefault(),
                Product = dbContext.MedicationProducts.Where(p => p.Id == l.MedicationProductId)
                    .Select(p => new { p.BrandNameEn, p.BrandNameAr, p.GlobalTradeItemNumber })
                    .FirstOrDefault(),
                ItemGtin = dbContext.Items.Where(i => i.Id == l.InventoryItemId).Select(i => i.Gtin).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken))
            .OrderBy(l => l.Id, LineOrder.Instance)
            .ToList();

        var patientName = patient is null ? string.Empty : $"{patient.FirstName} {patient.LastName}".Trim();
        var labels = new List<DispenseLabelDto>();

        // The facility behind this pharmacy, so a facility's own template for a class wins.
        var facilityId = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.Id == dispense.PharmacyLocationId)
            .Select(l => dbContext.Warehouses.Where(w => w.Id == l.WarehouseId).Select(w => w.FacilityId).FirstOrDefault())
            .FirstOrDefaultAsync(cancellationToken);

        // Whether this dispense came out of the compounding room, and of what kind. The class follows
        // the medicine and the preparation, not the person pressing print.
        var compounding = await dbContext.CompoundingOrders.AsNoTracking()
            .Where(co => co.PharmacyOrderId == dispense.PharmacyOrderId)
            .Select(co => new
            {
                CompoundingType = dbContext.CompoundingFormulaVersions
                    .Where(v => v.Id == co.CompoundingFormulaVersionId)
                    .Select(v => dbContext.CompoundingFormulas
                        .Where(f => f.Id == v.CompoundingFormulaId)
                        .Select(f => (CompoundingType?)f.CompoundingType)
                        .FirstOrDefault())
                    .FirstOrDefault(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        var isOutpatient = await dbContext.OutpatientPrescriptions.AsNoTracking()
            .AnyAsync(op => op.PharmacyOrderId == dispense.PharmacyOrderId, cancellationToken);

        var resolved = new Dictionary<PharmacyLabelClass, PharmacyLabelTemplate?>();

        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            var ordinal = index + 1;

            if (request.LineIds is { Count: > 0 } wanted && !wanted.Contains(line.Id))
                continue;

            var serial = DispenseLabelGs1.Serial(dispense.Number, ordinal);
            var gtin = DispenseLabelGs1.Gtin14(line.Product?.GlobalTradeItemNumber ?? line.ItemGtin);
            var (elementString, payload) = DispenseLabelGs1.Compose(gtin, line.LotNumber, line.ExpiryDate, serial);

            var isHazardous = (line.Concept?.IsHazardous ?? false)
                || compounding?.CompoundingType is CompoundingType.Hazardous;

            var labelClass = LabelClassRules.ForLine(
                isHazardous: isHazardous,
                isControlled: line.Concept?.IsControlled ?? false,
                isCompounded: compounding is not null,
                isIvAdmixture: compounding?.CompoundingType is CompoundingType.IvAdmixture,
                isOutpatient: isOutpatient);

            if (!resolved.TryGetValue(labelClass, out var pharmacyTemplate))
            {
                pharmacyTemplate = await labelTemplates.ResolveAsync(labelClass, facilityId, cancellationToken);
                resolved[labelClass] = pharmacyTemplate;
            }

            var content = new LabelContent(
                patientName,
                patient?.Mrn,
                null,
                line.Concept?.GenericNameEn ?? string.Empty,
                line.Concept?.GenericNameAr,
                line.Concept?.StrengthDisplay,
                line.Concept?.DoseForm,
                line.Concept?.DoseFormAr,
                line.Quantity,
                order?.DoseDisplay,
                order?.FrequencyDisplay,
                order?.Route.ToString(),
                order?.Instructions,
                line.LotNumber,
                line.ExpiryDate,
                beyondUseDate,
                line.Concept?.RequiresRefrigeration ?? false,
                isHazardous,
                locationName,
                null,
                serial);

            IReadOnlyList<RenderedLabelBlockDto> blocks;

            if (pharmacyTemplate is null)
            {
                // No template for this class: every block the data supports, which is what this query
                // did before HIS-103. A fallback by decision rather than by omission.
                blocks = PharmacyLabelRenderer.RenderFallback(content);
            }
            else if (PharmacyLabelRenderer.Check(pharmacyTemplate) is { } problem)
            {
                // Saving such a template is refused; a row that predates the rule is not. A hazardous
                // label with no warning is the thing the class exists to guarantee, so it does not print.
                return Result.Failure<DispenseLabelSheetDto>(Error.Conflict(
                    "LabelTemplate.MandatoryBlockMissing",
                    $"The {problem.LabelClass} label template is missing {string.Join(", ", problem.MissingMandatoryBlocks)}. "
                    + "Fix the template before printing."));
            }
            else
            {
                blocks = PharmacyLabelRenderer.Render(pharmacyTemplate, content);
            }

            labels.Add(new DispenseLabelDto(
                dispense.Id,
                dispense.Number,
                line.Id,
                ordinal,
                serial,
                dispense.PatientId,
                patientName,
                patient?.Mrn,
                line.Concept?.GenericNameEn ?? string.Empty,
                line.Concept?.GenericNameAr,
                line.Concept?.StrengthDisplay,
                line.Concept?.DoseForm,
                line.Concept?.DoseFormAr,
                line.Product?.BrandNameEn ?? string.Empty,
                line.Product?.BrandNameAr,
                order?.DoseDisplay,
                order?.FrequencyDisplay,
                order?.Route.ToString(),
                order?.Instructions,
                line.Quantity,
                line.LotNumber,
                line.ExpiryDate,
                beyondUseDate,
                line.Concept?.IsHighAlert ?? false,
                line.Concept?.IsLasa ?? false,
                line.Concept?.IsControlled ?? false,
                line.Concept?.RequiresRefrigeration ?? false,
                line.IsSubstitution,
                locationName,
                dispense.FinalizedAt,
                gtin,
                elementString,
                payload,
                labelClass,
                pharmacyTemplate?.Id,
                pharmacyTemplate?.Code,
                pharmacyTemplate?.LanguageOrder ?? LabelLanguageOrder.EnglishFirst,
                pharmacyTemplate is null,
                blocks));
        }

        return Result.Success(new DispenseLabelSheetDto(template, templates, labels));
    }
}

// ---- Scan back ------------------------------------------------------------------------------------

public sealed record DispenseScanResolutionDto(
    Guid DispenseId,
    string DispenseNumber,
    Guid DispenseLineId,
    int LineOrdinal,
    Guid PatientId,
    string PatientName,
    string? PatientMrn,
    string MedicationGenericName,
    string BrandName,
    decimal Quantity,
    string? LotNumber,
    DateOnly? ExpiryDate,
    DispenseStatus Status,
    IReadOnlyList<string> Warnings);

/// <summary>Resolves a scanned dispense label -- the GS1 payload, its element string, or a bare serial -- to its dispense line.</summary>
public sealed record ResolveDispenseScanQuery(string Code) : IQuery<Result<DispenseScanResolutionDto>>, IRequirePermission
{
    public string PermissionCode => GetDispenseLabelsQuery.LabelPermission;
}

public sealed class ResolveDispenseScanQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<ResolveDispenseScanQuery, Result<DispenseScanResolutionDto>>
{
    public async Task<Result<DispenseScanResolutionDto>> Handle(ResolveDispenseScanQuery request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Code))
            return Result.Failure<DispenseScanResolutionDto>(Error.Validation("DispenseScan.Empty", "Nothing was scanned."));

        // The element string with parentheses is what a person reads off the label; the parser wants
        // the transmitted form.
        var raw = request.Code.Trim();
        var gs1 = Gs1Parser.Parse(raw.StartsWith('(') ? StripParentheses(raw) : raw);

        var serial = gs1.SerialNumber ?? gs1.InternalReference ?? (gs1.HasAnything ? null : raw);
        var reference = DispenseLabelGs1.ReadSerial(serial);

        if (reference is not { } key)
            return Result.Failure<DispenseScanResolutionDto>(Error.NotFound("DispenseScan.NotADispenseLabel", "The code does not carry a dispense label serial."));

        var dispense = await dbContext.Dispenses.AsNoTracking()
            .Where(d => d.Number == key.DispenseNumber)
            .Select(d => new { d.Id, d.Number, d.PatientId, d.Status })
            .FirstOrDefaultAsync(cancellationToken);

        if (dispense is null)
            return Result.Failure<DispenseScanResolutionDto>(Error.NotFound("Dispense.NotFound", $"No dispense is numbered {key.DispenseNumber}."));

        var lineIds = (await dbContext.DispenseLines.AsNoTracking()
            .Where(l => l.DispenseId == dispense.Id)
            .Select(l => l.Id)
            .ToListAsync(cancellationToken))
            .Order(LineOrder.Instance)
            .ToList();

        if (key.LineOrdinal > lineIds.Count)
            return Result.Failure<DispenseScanResolutionDto>(Error.NotFound("DispenseLine.NotFound", $"Dispense {dispense.Number} has no line {key.LineOrdinal}."));

        var lineId = lineIds[key.LineOrdinal - 1];

        var line = await dbContext.DispenseLines.AsNoTracking()
            .Where(l => l.Id == lineId)
            .Select(l => new
            {
                l.Quantity,
                l.LotNumber,
                l.ExpiryDate,
                MedicationName = dbContext.MedicationConcepts.Where(c => c.Id == l.MedicationConceptId).Select(c => c.GenericNameEn).FirstOrDefault(),
                BrandName = dbContext.MedicationProducts.Where(p => p.Id == l.MedicationProductId).Select(p => p.BrandNameEn).FirstOrDefault(),
            })
            .FirstAsync(cancellationToken);

        var patient = await dbContext.Patients.AsNoTracking()
            .Where(p => p.Id == dispense.PatientId)
            .Select(p => new { p.Mrn, p.Name.FirstName, p.Name.LastName })
            .FirstOrDefaultAsync(cancellationToken);

        var warnings = new List<string>();

        if (gs1.LotNumber is { } scannedLot && !string.Equals(scannedLot, line.LotNumber, StringComparison.OrdinalIgnoreCase))
            warnings.Add($"The scanned lot ({scannedLot}) does not match the dispensed lot ({line.LotNumber ?? "none"}).");

        if (gs1.ExpiryDate is { } scannedExpiry && line.ExpiryDate is { } recorded && scannedExpiry != recorded)
            warnings.Add($"The scanned expiry ({scannedExpiry:yyyy-MM-dd}) does not match the dispensed expiry ({recorded:yyyy-MM-dd}).");

        if (line.ExpiryDate is { } expiry && expiry < DateOnly.FromDateTime(clock.UtcNow.UtcDateTime))
            warnings.Add($"The dispensed lot expired on {expiry:yyyy-MM-dd}.");

        if (dispense.Status == DispenseStatus.Reversed)
            warnings.Add("This dispense has been reversed.");

        return Result.Success(new DispenseScanResolutionDto(
            dispense.Id,
            dispense.Number,
            lineId,
            key.LineOrdinal,
            dispense.PatientId,
            patient is null ? string.Empty : $"{patient.FirstName} {patient.LastName}".Trim(),
            patient?.Mrn,
            line.MedicationName ?? string.Empty,
            line.BrandName ?? string.Empty,
            line.Quantity,
            line.LotNumber,
            line.ExpiryDate,
            dispense.Status,
            warnings));
    }

    /// <summary>(01)x(17)y(10)z(21)w → 01x17y10z&lt;GS&gt;21w: every variable-length value ends at the next "(".</summary>
    private static string StripParentheses(string elementString)
    {
        var result = new System.Text.StringBuilder();
        var segments = elementString.Split('(', StringSplitOptions.RemoveEmptyEntries);

        foreach (var segment in segments)
        {
            var close = segment.IndexOf(')');
            if (close < 0)
                continue;

            var ai = segment[..close];
            var value = segment[(close + 1)..];
            result.Append(ai).Append(value);

            if (ai is "10" or "21" or "30" or "91")
                result.Append((char)0x1D);
        }

        return result.ToString();
    }
}
