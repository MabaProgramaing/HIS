using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.PhysiotherapyAssessments;

/// <summary>
/// The assessment replaces the injury step of New Visit, so it is recorded and read under the same grants the
/// injury findings were: whoever could record a visit's injuries can record its assessment.
/// </summary>
public static class PhysiotherapyAssessmentPermissions
{
    public const string Read = "emr:anatomical-findings:read";

    public const string Write = "emr:anatomical-findings:write";
}

// --- the content: the form's 13 sections ----------------------------------------------------------

public enum DurationUnit { Days, Months, Years }

public enum ModeOfOnset { Sudden, Gradual, Traumatic }

public enum ConditionCourse { Improved, Stationary, Deteriorate }

public enum BodyView { Anterior, Posterior, Lateral }

public enum PainCharacter { Sharp, Dull, Throbbing, Burning, Cramping, Electric, Numbness, Tingling, PinsAndNeedles, Stabbing, Aching }

public enum BloodPressureStatus { Hyper, Hypotension, Normal }

public enum DiabetesStatus { Type1, Type2, NotDiabetic }

public enum AlcoholPattern { Continuous, Intermittent }

public enum PhysioAllergyAnswer { Yes, Unknown }

public enum MaritalStatus { Married, Single }

public enum FamilySupport { Supported, NotSupported }

public enum SocioeconomicStatus { Poor, Fair, Good, Excellent }

public enum PostureFinding { Scoliosis, Kyphosis, Lordosis }

public enum SymmetryFinding { ScapularWinging, ShoulderSymmetry, HipSymmetry }

public enum SkinFinding { Redness, Bruises, Swelling, Scar, Edema }

public enum ScarAdherence { Adherent, NonAdherent }

public enum SwellingType { Pitting, NonPitting }

public enum EndFeel { Normal, Abnormal }

/// <summary>A value with its unit of days, months or years (date of onset, onset of a pain).</summary>
public sealed record DurationValue(int? Value, DurationUnit? Unit);

/// <summary>A Yes/No answer that, when Yes, carries its explanation.</summary>
public sealed record YesNoExplained(bool? Answer, string? Explanation);

/// <summary>A month and year ("since").</summary>
public sealed record MonthYear(int? Month, int? Year);

public sealed record PresentHistory(DurationValue? DateOfOnset, string? MechanismOfInjury, ModeOfOnset? ModeOfOnset, ConditionCourse? Condition);

/// <summary>
/// One SOCRATE pain: its circle on the body diagram (centre and radius as fractions of the view, so it scales
/// with the drawing) and the properties recorded per pain -- every SOCRATE property except radiation and
/// associated symptoms, which are recorded once for the whole assessment.
/// </summary>
public sealed record PainSite(
    BodyView View,
    decimal X,
    decimal Y,
    decimal Radius,
    DurationValue? Onset,
    IReadOnlyList<PainCharacter>? Character,
    int? MorningNprs,
    int? DayActivityNprs,
    int? NightNprs,
    string? ExacerbatingRelievingFactor,
    int? SeverityNprs);

public sealed record PainAssessment(bool NotApplicable, IReadOnlyList<PainSite>? Sites, bool? Radiation, string? AssociatedSymptoms);

public sealed record SubjectiveExamination(PresentHistory? PresentHistory, PainAssessment? Pain);

public sealed record PastHistory(
    bool? Tuberculosis, bool? BronchialAsthma, BloodPressureStatus? BloodPressure, DiabetesStatus? Diabetes,
    YesNoExplained? CardiacProblems, YesNoExplained? PreviousInjuriesFractures, YesNoExplained? Surgeries);

public sealed record FamilyHistory(YesNoExplained? Hereditary, bool? Consanguinity);

public sealed record PersonalHistory(
    int? CigarettesPerDay, MonthYear? CigarettesSince, string? AlcoholAmount, AlcoholPattern? AlcoholPattern, MonthYear? AlcoholSince);

public sealed record PhysioMedicalHistory(string? CurrentMedication, string? LongTermMedicationUse, PhysioAllergyAnswer? Allergies, string? AllergyCause);

public sealed record SocialHistory(
    string? Occupation, string? HobbiesSportsRecreation, int? HomeFloorNumber, int? HomeStairs, MaritalStatus? MaritalStatus,
    int? Sons, int? Daughters, FamilySupport? Family, SocioeconomicStatus? SocioeconomicStatus);

public sealed record GeneralObservation(
    string? AnteriorView, string? LateralView, string? PosteriorView,
    IReadOnlyList<PostureFinding>? Posture, IReadOnlyList<SymmetryFinding>? Symmetry, bool? AbnormalGait);

public sealed record LocalObservation(
    IReadOnlyList<SkinFinding>? SkinSoftTissue, string? AttitudeSupine, string? AttitudeSitting, string? AttitudeStanding, string? Deformities);

public sealed record Observation(GeneralObservation? General, LocalObservation? Local);

public sealed record Palpation(
    string? Temperature, string? Tenderness, string? TemperatureVariationOfSkin, string? Spasm, ScarAdherence? Scar,
    SwellingType? Swelling, string? CrepitusAbnormalSounds, string? Adhesion);

public sealed record PhysioVitalSigns(int? SystolicBp, int? DiastolicBp, int? HeartRate, int? RespiratoryRate, decimal? Temperature, int? SpO2);

public sealed record RangeOfMotion(string? Active, string? Passive);

public sealed record SensoryAssessment(
    string? Pain, string? Temperature, string? LightTouch, string? Pressure,
    string? MovementSense, string? PositionSense,
    string? Stereognosis, string? TactileLocalization, string? TwoPointDiscrimination);

public sealed record Reflexes(
    string? Biceps, string? Triceps, string? Patellar, string? Achilles,
    string? Abdominal, string? Plantar, string? Cremasteric,
    string? Babinski, string? Hoffman, string? Clonus);

public sealed record LimbLength(string? Apparent, string? True);

public sealed record GaitAssessment(string? TypeOfGait, string? StrideLength, string? StepLength);

public sealed record ObjectiveExamination(
    Observation? Observation,
    Palpation? Palpation,
    PhysioVitalSigns? VitalSigns,
    RangeOfMotion? RangeOfMotion,
    EndFeel? EndFeel,
    string? ManualMuscleTesting,
    SensoryAssessment? Sensory,
    Reflexes? Reflexes,
    string? DermatomesMyotomes,
    LimbLength? LimbLength,
    GaitAssessment? Gait,
    string? Adl,
    string? SpecialTests,
    string? XrayMriEmg,
    string? Balance,
    string? MusclesTone,
    string? Coordination);

public sealed record IcfAnalysis(
    string? BodyStructureFunction, string? ActivityLimitations, string? ParticipationRestrictions,
    string? EnvironmentalFactors, string? PersonalFactors);

public sealed record Goals(string? ShortTerm, string? LongTerm);

public sealed record PhysiotherapyAssessmentContent(
    SubjectiveExamination? Subjective,
    PastHistory? PastHistory,
    FamilyHistory? FamilyHistory,
    PersonalHistory? PersonalHistory,
    PhysioMedicalHistory? MedicalHistory,
    SocialHistory? SocialHistory,
    string? FunctionalHistory,
    ObjectiveExamination? Objective,
    string? SummaryMainProblem,
    IcfAnalysis? Icf,
    Goals? Goals,
    string? TreatmentPlan,
    string? HomeProgramme);

public static class PhysiotherapyAssessmentDocument
{
    public const int MaxTextLength = 2000;
    public const int MaxPainSites = 20;

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static string Serialize(PhysiotherapyAssessmentContent content) => JsonSerializer.Serialize(content, JsonOptions);

    public static PhysiotherapyAssessmentContent Deserialize(string json) =>
        JsonSerializer.Deserialize<PhysiotherapyAssessmentContent>(json, JsonOptions)
        ?? throw new InvalidOperationException("The stored physiotherapy assessment is empty.");
}

// --- DTOs and requests ----------------------------------------------------------------------------

public sealed record PhysiotherapyAssessmentDto(
    Guid Id, Guid PatientId, Guid EncounterId, int SchemaVersion, PhysiotherapyAssessmentContent Content, Guid AssessedBy, DateTimeOffset AssessedAt);

public sealed record RecordPhysiotherapyAssessmentCommand(Guid EncounterId, PhysiotherapyAssessmentContent Content)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => PhysiotherapyAssessmentPermissions.Write;
}

public sealed record GetPhysiotherapyAssessmentQuery(Guid EncounterId) : IQuery<Result<PhysiotherapyAssessmentDto>>, IRequirePermission
{
    public string PermissionCode => PhysiotherapyAssessmentPermissions.Read;
}

// --- validation -----------------------------------------------------------------------------------

public sealed class RecordPhysiotherapyAssessmentCommandValidator : AbstractValidator<RecordPhysiotherapyAssessmentCommand>
{
    private const int MaxText = PhysiotherapyAssessmentDocument.MaxTextLength;

    public RecordPhysiotherapyAssessmentCommandValidator()
    {
        RuleFor(x => x.EncounterId).NotEmpty();
        RuleFor(x => x.Content).NotNull();

        RuleFor(x => x.Content).Must(TextWithinLimit)
            .WithMessage($"Each entry is at most {MaxText} characters.")
            .When(x => x.Content is not null);

        RuleFor(x => x.Content).Must(EnumsDefined)
            .WithMessage("An option is not one of the form's choices.")
            .When(x => x.Content is not null);

        When(x => x.Content?.Subjective?.PresentHistory?.DateOfOnset is not null, () =>
            RuleFor(x => x.Content.Subjective!.PresentHistory!.DateOfOnset!).SetValidator(new DurationValidator()));

        When(x => x.Content?.Subjective?.Pain is not null, () =>
        {
            RuleFor(x => x.Content.Subjective!.Pain!.Sites)
                .Must(sites => sites is null || sites.Count <= PhysiotherapyAssessmentDocument.MaxPainSites)
                .WithMessage($"At most {PhysiotherapyAssessmentDocument.MaxPainSites} pain sites.");

            RuleForEach(x => x.Content.Subjective!.Pain!.Sites).SetValidator(new PainSiteValidator());
        });

        When(x => x.Content?.PersonalHistory is not null, () =>
        {
            RuleFor(x => x.Content.PersonalHistory!.CigarettesPerDay).GreaterThanOrEqualTo(0);
            RuleFor(x => x.Content.PersonalHistory!.CigarettesSince).SetValidator(new MonthYearValidator()!);
            RuleFor(x => x.Content.PersonalHistory!.AlcoholSince).SetValidator(new MonthYearValidator()!);
        });

        When(x => x.Content?.SocialHistory is not null, () =>
        {
            RuleFor(x => x.Content.SocialHistory!.HomeFloorNumber).GreaterThanOrEqualTo(0);
            RuleFor(x => x.Content.SocialHistory!.HomeStairs).GreaterThanOrEqualTo(0);
            RuleFor(x => x.Content.SocialHistory!.Sons).GreaterThanOrEqualTo(0);
            RuleFor(x => x.Content.SocialHistory!.Daughters).GreaterThanOrEqualTo(0);
        });

        When(x => x.Content?.Objective?.VitalSigns is not null, () =>
        {
            RuleFor(x => x.Content.Objective!.VitalSigns!.SystolicBp).InclusiveBetween(0, 400);
            RuleFor(x => x.Content.Objective!.VitalSigns!.DiastolicBp).InclusiveBetween(0, 300);
            RuleFor(x => x.Content.Objective!.VitalSigns!.HeartRate).InclusiveBetween(0, 400);
            RuleFor(x => x.Content.Objective!.VitalSigns!.RespiratoryRate).InclusiveBetween(0, 200);
            RuleFor(x => x.Content.Objective!.VitalSigns!.Temperature).InclusiveBetween(20m, 50m);
            RuleFor(x => x.Content.Objective!.VitalSigns!.SpO2).InclusiveBetween(0, 100);
        });
    }

    private static bool TextWithinLimit(PhysiotherapyAssessmentContent content) =>
        Texts(content).All(text => text is null || text.Length <= MaxText);

    /// <summary>Every narrative entry in the document, walked by reflection so a new one cannot escape the limit.</summary>
    private static IEnumerable<string?> Texts(object? node)
    {
        if (node is null)
            yield break;

        if (node is string text)
        {
            yield return text;
            yield break;
        }

        if (node is System.Collections.IEnumerable items)
        {
            foreach (var item in items)
                foreach (var nested in Texts(item))
                    yield return nested;

            yield break;
        }

        var type = node.GetType();
        if (type.IsPrimitive || type.IsEnum || node is decimal)
            yield break;

        foreach (var property in type.GetProperties())
            foreach (var nested in Texts(property.GetValue(node)))
                yield return nested;
    }

    /// <summary>JSON can carry a number for an enum; every choice must be one of the form's own options.</summary>
    private static bool EnumsDefined(PhysiotherapyAssessmentContent content) => Enums(content).All(value => Enum.IsDefined(value.GetType(), value));

    private static IEnumerable<object> Enums(object? node)
    {
        if (node is null || node is string)
            yield break;

        var type = node.GetType();

        if (type.IsEnum)
        {
            yield return node;
            yield break;
        }

        if (node is System.Collections.IEnumerable items)
        {
            foreach (var item in items)
                foreach (var nested in Enums(item))
                    yield return nested;

            yield break;
        }

        if (type.IsPrimitive || node is decimal)
            yield break;

        foreach (var property in type.GetProperties())
            foreach (var nested in Enums(property.GetValue(node)))
                yield return nested;
    }

    private sealed class DurationValidator : AbstractValidator<DurationValue>
    {
        public DurationValidator()
        {
            RuleFor(x => x.Value).GreaterThanOrEqualTo(0);
            RuleFor(x => x.Unit).NotNull().When(x => x.Value is not null).WithMessage("Choose days, months or years.");
        }
    }

    private sealed class MonthYearValidator : AbstractValidator<MonthYear>
    {
        public MonthYearValidator()
        {
            RuleFor(x => x.Month).InclusiveBetween(1, 12);
            RuleFor(x => x.Year).InclusiveBetween(1900, 2200);
        }
    }

    private sealed class PainSiteValidator : AbstractValidator<PainSite>
    {
        public PainSiteValidator()
        {
            RuleFor(x => x.X).InclusiveBetween(0m, 1m);
            RuleFor(x => x.Y).InclusiveBetween(0m, 1m);
            RuleFor(x => x.Radius).GreaterThan(0m).LessThanOrEqualTo(0.5m);
            RuleFor(x => x.Onset).SetValidator(new DurationValidator()!);

            // Time of day is scored 1-10 on the NPRS, as the form writes it; severity spans the 0-10 scale.
            RuleFor(x => x.MorningNprs).InclusiveBetween(1, 10);
            RuleFor(x => x.DayActivityNprs).InclusiveBetween(1, 10);
            RuleFor(x => x.NightNprs).InclusiveBetween(1, 10);
            RuleFor(x => x.SeverityNprs).InclusiveBetween(0, 10);
            RuleFor(x => x.Character).Must(c => c is null || c.Distinct().Count() == c.Count).WithMessage("A character is listed twice.");
        }
    }
}

// --- handlers -------------------------------------------------------------------------------------

public sealed class RecordPhysiotherapyAssessmentCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<RecordPhysiotherapyAssessmentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordPhysiotherapyAssessmentCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("PhysiotherapyAssessment.NoUser", "No signed-in user."));

        var encounter = await dbContext.Encounters.AsNoTracking()
            .Where(e => e.Id == request.EncounterId)
            .Select(e => new { e.Id, e.PatientId })
            .FirstOrDefaultAsync(cancellationToken);

        if (encounter is null)
            return Result.Failure<Guid>(Error.NotFound("PhysiotherapyAssessment.EncounterNotFound", "The visit was not found."));

        if (await dbContext.PhysiotherapyAssessments.AsNoTracking().AnyAsync(a => a.EncounterId == request.EncounterId, cancellationToken))
            return Result.Failure<Guid>(Error.Conflict("PhysiotherapyAssessment.AlreadyRecorded", "This visit already has a physiotherapy assessment."));

        var content = Normalize(request.Content);
        var assessment = PhysiotherapyAssessment.Record(
            encounter.PatientId, encounter.Id, PhysiotherapyAssessmentDocument.Serialize(content), userId, clock.UtcNow);

        await unitOfWork.Repository<PhysiotherapyAssessment>().AddAsync(assessment, cancellationToken);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException)
        {
            return Result.Failure<Guid>(Error.Conflict("PhysiotherapyAssessment.AlreadyRecorded", "This visit already has a physiotherapy assessment."));
        }

        return Result.Success(assessment.Id);
    }

    /// <summary>
    /// Applies the form's own rules: "Not applicable" pain carries no SOCRATE answers, an explanation exists only
    /// behind a Yes, and the allergy cause only behind "Yes".
    /// </summary>
    internal static PhysiotherapyAssessmentContent Normalize(PhysiotherapyAssessmentContent content)
    {
        var pain = content.Subjective?.Pain;

        if (pain is { NotApplicable: true })
            pain = new PainAssessment(true, null, null, null);

        static YesNoExplained? Explained(YesNoExplained? answer) =>
            answer is null ? null : answer with { Explanation = answer.Answer == true ? Trim(answer.Explanation) : null };

        var past = content.PastHistory is { } p
            ? p with { CardiacProblems = Explained(p.CardiacProblems), PreviousInjuriesFractures = Explained(p.PreviousInjuriesFractures), Surgeries = Explained(p.Surgeries) }
            : null;

        var family = content.FamilyHistory is { } f ? f with { Hereditary = Explained(f.Hereditary) } : null;

        var medical = content.MedicalHistory is { } m
            ? m with { AllergyCause = m.Allergies == PhysioAllergyAnswer.Yes ? Trim(m.AllergyCause) : null }
            : null;

        return content with
        {
            Subjective = content.Subjective is { } s ? s with { Pain = pain } : null,
            PastHistory = past,
            FamilyHistory = family,
            MedicalHistory = medical,
        };
    }

    private static string? Trim(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

public sealed class GetPhysiotherapyAssessmentQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPhysiotherapyAssessmentQuery, Result<PhysiotherapyAssessmentDto>>
{
    public async Task<Result<PhysiotherapyAssessmentDto>> Handle(GetPhysiotherapyAssessmentQuery request, CancellationToken cancellationToken)
    {
        var assessment = await dbContext.PhysiotherapyAssessments.AsNoTracking()
            .FirstOrDefaultAsync(a => a.EncounterId == request.EncounterId, cancellationToken);

        if (assessment is null)
            return Result.Failure<PhysiotherapyAssessmentDto>(
                Error.NotFound("PhysiotherapyAssessment.NotFound", "This visit has no physiotherapy assessment."));

        return Result.Success(new PhysiotherapyAssessmentDto(
            assessment.Id, assessment.PatientId, assessment.EncounterId, assessment.SchemaVersion,
            PhysiotherapyAssessmentDocument.Deserialize(assessment.ContentJson), assessment.AssessedBy, assessment.AssessedAt));
    }
}
