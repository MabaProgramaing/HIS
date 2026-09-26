using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Pickup;

// ---- DTOs ------------------------------------------------------------------------------------

/// <summary>One medicine on the patient's leaflet (spec §13 "print or electronic medication instructions").</summary>
public sealed record MedicationInstructionLineDto(
    Guid DispenseLineId,
    string MedicationName,
    string? BrandName,
    string? StrengthDisplay,
    string? DoseFormName,
    decimal Quantity,
    string? DoseInstruction,
    string? ScheduleInstruction,
    string? RouteInstruction,
    string? TechniqueNote,
    IReadOnlyList<string> Precautions,
    string? StorageInstruction,
    DateOnly? ExpiryDate,
    string? LotNumber);

/// <summary>
/// The leaflet that goes in the bag (spec §13). Rendered from the structured order and catalogue
/// data rather than from free text, so the same dispense produces the same sheet in either language
/// and nothing depends on somebody having typed the instructions correctly into a comment.
/// </summary>
public sealed record MedicationInstructionSheetDto(
    Guid DispenseId,
    string DispenseNumber,
    Guid PatientId,
    string PatientName,
    string? PatientMrn,
    CounselingLanguage Language,
    bool IsRightToLeft,
    string PharmacyLocationName,
    DateTimeOffset? DispensedAt,
    IReadOnlyList<MedicationInstructionLineDto> Lines,
    IReadOnlyList<string> GeneralAdvice);

// ---- Query -----------------------------------------------------------------------------------

/// <summary>
/// The patient leaflet for one dispense, in the language asked for -- or, when none is asked for,
/// the one the patient's record says they read.
/// </summary>
public sealed record GetMedicationInstructionsQuery(Guid DispenseId, CounselingLanguage? Language = null)
    : IQuery<Result<MedicationInstructionSheetDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:pickup:read";
}

public sealed class GetMedicationInstructionsQueryValidator : AbstractValidator<GetMedicationInstructionsQuery>
{
    public GetMedicationInstructionsQueryValidator() => RuleFor(x => x.DispenseId).NotEmpty();
}

public sealed class GetMedicationInstructionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetMedicationInstructionsQuery, Result<MedicationInstructionSheetDto>>
{
    public async Task<Result<MedicationInstructionSheetDto>> Handle(
        GetMedicationInstructionsQuery request, CancellationToken cancellationToken)
    {
        var dispense = await dbContext.Dispenses.AsNoTracking()
            .Where(d => d.Id == request.DispenseId)
            .Select(d => new
            {
                d.Id,
                d.Number,
                d.PatientId,
                d.PharmacyOrderId,
                d.PharmacyLocationId,
                d.FinalizedAt,
                LocationName = dbContext.PharmacyLocations.Where(l => l.Id == d.PharmacyLocationId).Select(l => l.NameEn).FirstOrDefault(),
                Patient = dbContext.Patients.Where(p => p.Id == d.PatientId)
                    .Select(p => new { p.Mrn, p.Name.FirstName, p.Name.LastName, p.PreferredLanguage })
                    .FirstOrDefault(),
                Order = dbContext.PharmacyOrders.Where(o => o.Id == d.PharmacyOrderId)
                    .Select(o => new { o.DoseDisplay, o.FrequencyDisplay, o.Route, o.Instructions })
                    .FirstOrDefault(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (dispense is null)
            return Result.Failure<MedicationInstructionSheetDto>(Error.NotFound("Dispense.NotFound", "The requested dispense does not exist."));

        var language = request.Language ?? LanguageOf(dispense.Patient?.PreferredLanguage);

        var lines = await dbContext.DispenseLines.AsNoTracking()
            .Where(l => l.DispenseId == dispense.Id)
            .Select(l => new
            {
                l.Id,
                l.Quantity,
                l.LotNumber,
                l.ExpiryDate,
                Concept = dbContext.MedicationConcepts.Where(c => c.Id == l.MedicationConceptId)
                    .Select(c => new
                    {
                        c.GenericNameEn,
                        c.GenericNameAr,
                        c.StrengthDisplay,
                        c.IsControlled,
                        c.IsHighAlert,
                        c.IsHazardous,
                        c.RequiresRefrigeration,
                        c.RequiresLightProtection,
                        DoseFormEn = dbContext.ClinicalCatalogItems.Where(i => i.Id == c.DoseFormItemId).Select(i => i.NameEn).FirstOrDefault(),
                        DoseFormAr = dbContext.ClinicalCatalogItems.Where(i => i.Id == c.DoseFormItemId).Select(i => i.NameAr).FirstOrDefault(),
                    })
                    .FirstOrDefault(),
                Product = dbContext.MedicationProducts.Where(p => p.Id == l.MedicationProductId)
                    .Select(p => new { p.BrandNameEn, p.BrandNameAr })
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var arabic = language is CounselingLanguage.Arabic;

        var sheetLines = lines
            .Select(l => new MedicationInstructionLineDto(
                l.Id,
                Pick(arabic, l.Concept?.GenericNameAr, l.Concept?.GenericNameEn) ?? string.Empty,
                Pick(arabic, l.Product?.BrandNameAr, l.Product?.BrandNameEn),
                l.Concept?.StrengthDisplay,
                Pick(arabic, l.Concept?.DoseFormAr, l.Concept?.DoseFormEn),
                l.Quantity,
                dispense.Order?.DoseDisplay,
                dispense.Order?.FrequencyDisplay,
                RouteInstruction(arabic, dispense.Order?.Route),
                TechniqueNote(arabic, l.Concept?.DoseFormEn),
                Precautions(arabic, l.Concept?.IsControlled ?? false, l.Concept?.IsHighAlert ?? false, l.Concept?.IsHazardous ?? false),
                StorageInstruction(arabic, l.Concept?.RequiresRefrigeration ?? false, l.Concept?.RequiresLightProtection ?? false),
                l.ExpiryDate,
                l.LotNumber))
            .ToList();

        return Result.Success(new MedicationInstructionSheetDto(
            dispense.Id,
            dispense.Number,
            dispense.PatientId,
            dispense.Patient is null ? string.Empty : $"{dispense.Patient.FirstName} {dispense.Patient.LastName}",
            dispense.Patient?.Mrn,
            language,
            arabic,
            dispense.LocationName ?? string.Empty,
            dispense.FinalizedAt,
            sheetLines,
            GeneralAdvice(arabic, dispense.Order?.Instructions)));
    }

    /// <summary>
    /// The patient's recorded language, read loosely: the stored value is a free-text label beside a
    /// coded item, and anything that is not recognisably Arabic gets the English sheet rather than a
    /// guess.
    /// </summary>
    internal static CounselingLanguage LanguageOf(string? preferredLanguage) =>
        preferredLanguage is { Length: > 0 } value
        && (value.Contains("arab", StringComparison.OrdinalIgnoreCase) || value.Contains('ع'))
            ? CounselingLanguage.Arabic
            : CounselingLanguage.English;

    private static string? Pick(bool arabic, string? ar, string? en) =>
        arabic ? (string.IsNullOrWhiteSpace(ar) ? en : ar) : en;

    private static string? RouteInstruction(bool arabic, Domain.Entities.Emr.MedicationRoute? route) => route switch
    {
        null => null,
        Domain.Entities.Emr.MedicationRoute.Oral => arabic ? "يؤخذ عن طريق الفم" : "Take by mouth",
        Domain.Entities.Emr.MedicationRoute.Topical => arabic ? "يوضع على الجلد" : "Apply to the skin",
        Domain.Entities.Emr.MedicationRoute.Inhalation => arabic ? "يُستنشق" : "Inhale",
        Domain.Entities.Emr.MedicationRoute.Rectal => arabic ? "يُستخدم شرجيًا" : "Use rectally",
        Domain.Entities.Emr.MedicationRoute.Ophthalmic => arabic ? "يوضع في العين" : "Use in the eye",
        Domain.Entities.Emr.MedicationRoute.Otic => arabic ? "يوضع في الأذن" : "Use in the ear",
        Domain.Entities.Emr.MedicationRoute.Nasal => arabic ? "يُستخدم في الأنف" : "Use in the nose",
        _ => arabic ? "يُعطى من قِبل مختص رعاية صحية" : "Given by a healthcare professional",
    };

    /// <summary>
    /// The one line a form needs that a dose does not say. Deliberately short: a leaflet that
    /// explains everything is a leaflet nobody reads, and the pharmacist covers technique in person
    /// (spec §31) with the counselling record to show for it.
    /// </summary>
    private static string? TechniqueNote(bool arabic, string? doseForm) => doseForm?.ToLowerInvariant() switch
    {
        null => null,
        var f when f.Contains("inhal") => arabic
            ? "رُجّ الجهاز قبل الاستعمال، وازفر ثم استنشق ببطء، واحبس نفسك عشر ثوانٍ."
            : "Shake the inhaler, breathe out, then breathe in slowly and hold for ten seconds.",
        var f when f.Contains("drop") => arabic
            ? "اغسل يديك، ولا تلمس طرف القطارة بشيء."
            : "Wash your hands and do not let the dropper tip touch anything.",
        var f when f.Contains("inject") || f.Contains("syringe") => arabic
            ? "استخدم موضعًا مختلفًا في كل مرة، وتخلّص من الإبرة في العبوة الحادة."
            : "Use a different site each time and put the needle in the sharps bin.",
        var f when f.Contains("suspen") || f.Contains("syrup") => arabic
            ? "رُجّ العبوة جيدًا قبل كل جرعة، وقِس بالمكيال المرفق لا بملعقة المطبخ."
            : "Shake well before each dose and measure with the supplied spoon, not a kitchen one.",
        _ => null,
    };

    private static IReadOnlyList<string> Precautions(bool arabic, bool controlled, bool highAlert, bool hazardous)
    {
        var lines = new List<string>();

        if (controlled)
        {
            lines.Add(arabic
                ? "دواء مراقب: لا تشاركه مع أحد، واحفظه في مكان آمن."
                : "Controlled medicine: never share it, and keep it somewhere secure.");
        }

        if (highAlert)
        {
            lines.Add(arabic
                ? "دواء عالي الخطورة: التزم بالجرعة تمامًا، ولا تضاعفها إذا نسيت جرعة."
                : "High-alert medicine: keep to the exact dose, and do not double up if you miss one.");
        }

        if (hazardous)
        {
            lines.Add(arabic
                ? "تعامل بحذر: اغسل يديك بعد كل استعمال، وأبعده عن الأطفال والحوامل."
                : "Handle with care: wash your hands after each use and keep it away from children and anyone pregnant.");
        }

        return lines;
    }

    private static string? StorageInstruction(bool arabic, bool refrigerated, bool lightProtected)
    {
        if (refrigerated && lightProtected)
        {
            return arabic
                ? "يُحفظ في الثلاجة (2–8 °م) بعيدًا عن الضوء. لا يُجمّد."
                : "Keep in the fridge (2–8 °C), away from light. Do not freeze.";
        }

        if (refrigerated)
            return arabic ? "يُحفظ في الثلاجة (2–8 °م). لا يُجمّد." : "Keep in the fridge (2–8 °C). Do not freeze.";

        if (lightProtected)
            return arabic ? "يُحفظ في عبوته الأصلية بعيدًا عن الضوء." : "Keep in its original packaging, away from light.";

        return arabic
            ? "يُحفظ في مكان جاف وبارد بعيدًا عن متناول الأطفال."
            : "Keep in a cool, dry place out of the reach of children.";
    }

    private static IReadOnlyList<string> GeneralAdvice(bool arabic, string? orderInstructions)
    {
        var lines = new List<string>
        {
            arabic
                ? "أكمل المدة الموصوفة كاملة حتى لو تحسّنت حالتك."
                : "Finish the course as prescribed, even if you feel better.",
            arabic
                ? "إن ظهرت أعراض غير متوقعة، تواصل مع الصيدلية أو طبيبك."
                : "If anything unexpected happens, contact the pharmacy or your doctor.",
        };

        // The prescriber's own words come last and are never rewritten.
        if (!string.IsNullOrWhiteSpace(orderInstructions))
            lines.Add(orderInstructions.Trim());

        return lines;
    }
}
