using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Features.Pharmacy.DoseSafety;

// ---- Dose safety calculations (spec §20; HIS-088) ------------------------------------------------
//
// Three calculations a pharmacist does by hand today, done once and kept: renal function by the
// facility's chosen equation, the paediatric limits from the EMR dose rules, and the infusion rate.
//
// The reason to store them rather than just show them is that the arithmetic is only half the
// answer. A creatinine clearance is worth nothing without the weight and creatinine it came from,
// the equation that produced it and the moment it was true -- and a year later, asked why a dose was
// reduced, "the system calculated 38 mL/min" is not an answer unless the inputs are beside it.

/// <summary>
/// What the pharmacist supplies that the order does not say (spec §20). An infusion's volume and
/// duration are made-up decisions and cannot be read off the order, so they are left null rather
/// than guessed, and a limit that needs one it does not have reports that it could not be evaluated.
///
/// <para>
/// <see cref="DosesPerDay"/> is no longer in that category (HIS-105). The order's frequency
/// catalogue item now carries its own dosing semantics, so the day's administrations are resolved
/// from the catalogue and this field is an <em>override</em> for the case the catalogue cannot
/// describe. Supplying it wins; leaving it null is the normal path.
/// </para>
/// </summary>
public sealed record DoseCalculationInputs(
    int? DosesPerDay = null,
    decimal? TotalVolumeMl = null,
    int? DurationMinutes = null);

public sealed record DoseCalculationDto(
    Guid Id,
    Guid PharmacyOrderId,
    Guid? PharmacyVerificationId,
    DateTimeOffset CalculatedAt,
    Guid CalculatedByUserId,
    string CalculatedByName,
    int? AgeYears,
    string? BiologicalSex,
    decimal? WeightKg,
    decimal? HeightCm,
    decimal? SerumCreatinineMgDl,
    decimal? BodySurfaceAreaM2,
    bool InputsFresh,
    RenalFunctionMethod? RenalMethod,
    string? RenalMethodVersion,
    decimal? RenalFunctionMlMin,
    decimal? DosePerKg,
    decimal? MaxDosePerKg,
    decimal? DosePerKgPerDay,
    decimal? MaxDosePerKgPerDay,
    decimal? DosePerBsa,
    decimal? MaxDosePerBsa,
    decimal? MaxSingleDose,
    DoseCheckOutcome PaediatricOutcome,
    decimal? ConcentrationMgPerMl,
    decimal? TotalVolumeMl,
    int? DurationMinutes,
    decimal? RateMlPerHour,
    string? Notes);

/// <summary>
/// Runs the calculations for one order and returns the record, unsaved (spec §20).
///
/// Static, and handed its dependencies, for the same reason as the other pharmacy gates: the
/// verification handler already takes six constructor arguments, and a seventh would be a change to
/// every test that builds one.
/// </summary>
public static class DoseCalculationService
{
    /// <summary>
    /// The day's administrations as the frequency catalogue defines them, or null when the order has
    /// no frequency item, the item has no definition, or the definition is PRN without a ceiling.
    /// Every one of those three is a gap the unmapped-frequency report lists rather than a number to
    /// invent: a silently assumed "once daily" turns a missing check into a passing one.
    /// </summary>
    public static async Task<decimal?> DosesPerDayFromFrequencyAsync(
        IApplicationDbContext dbContext,
        PharmacyOrder order,
        CancellationToken cancellationToken)
    {
        if (order.FrequencyItemId is not { } itemId)
            return null;

        var definition = await dbContext.FrequencyDefinitions.AsNoTracking()
            .FirstOrDefaultAsync(f => f.ClinicalCatalogItemId == itemId, cancellationToken);

        return definition?.AdministrationsPerDay;
    }

    public static async Task<DoseCalculation> ComputeAsync(
        IApplicationDbContext dbContext,
        PharmacyOrder order,
        PatientParametersDto parameters,
        DoseCalculationInputs inputs,
        Guid calculatedByUserId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        // Fresh here means the renal estimate's own inputs: an estimate from a stale weight is the
        // thing this whole feature exists to stop being mistaken for a measurement.
        var inputsFresh = parameters.Parameters
            .Where(p => p.Kind is ParameterKind.Weight or ParameterKind.Creatinine)
            .All(p => p.Freshness == ParameterFreshness.Fresh);

        var calculation = DoseCalculation.Create(order.Id, order.PatientId, calculatedByUserId, now, inputsFresh);

        calculation.RecordInputs(
            parameters.AgeYears,
            parameters.BiologicalSex,
            parameters.WeightKg,
            parameters.HeightCm,
            parameters.SerumCreatinineMgDl,
            parameters.BodySurfaceAreaM2);

        calculation.RecordRenalFunction(
            parameters.RenalMethod,
            parameters.RenalMethodVersion ?? DoseCalculationFormulas.CockcroftGaultVersion,
            parameters.EstimatedCreatinineClearanceMlMin);

        var limits = await LimitsForAsync(dbContext, order, parameters.AgeYears, cancellationToken);

        // The whole point of HIS-105: the day's administrations come from the frequency the
        // prescriber chose, not from whatever a pharmacist types into the request. An explicit value
        // still wins, because a catalogue cannot describe every regimen; null on both sides leaves
        // the per-day limit reporting CannotEvaluate, which is the honest answer and not "once daily".
        var dosesPerDay = inputs.DosesPerDay ?? await DosesPerDayFromFrequencyAsync(dbContext, order, cancellationToken);

        var check = DoseCalculationFormulas.PaediatricCheck(
            order.DoseValue,
            parameters.WeightKg,
            dosesPerDay,
            limits.MaxPerKg,
            limits.MaxPerKgPerDay,
            limits.MaxSingleDose,
            parameters.BodySurfaceAreaM2,
            limits.MaxPerBsa);

        calculation.RecordPaediatricCheck(
            check.Outcome,
            check.PerKg,
            limits.MaxPerKg,
            check.PerKgPerDay,
            limits.MaxPerKgPerDay,
            limits.MaxSingleDose,
            check.PerBsa,
            limits.MaxPerBsa);

        calculation.RecordInfusion(
            DoseCalculationFormulas.ConcentrationMgPerMl(order.DoseValue, inputs.TotalVolumeMl),
            inputs.TotalVolumeMl,
            inputs.DurationMinutes,
            DoseCalculationFormulas.RateMlPerHour(inputs.TotalVolumeMl, inputs.DurationMinutes));

        calculation.SetNotes(Describe(check.Outcome, limits.Source));

        return calculation;
    }

    /// <summary>The strictest limit any applicable EMR dose rule sets, and where it came from.</summary>
    private static async Task<DoseLimits> LimitsForAsync(
        IApplicationDbContext dbContext, PharmacyOrder order, int? ageYears, CancellationToken cancellationToken)
    {
        var definitionId = order.MedicationConceptId is { } conceptId
            ? await dbContext.MedicationConcepts.AsNoTracking()
                .Where(c => c.Id == conceptId)
                .Select(c => c.MedicationDefinitionId)
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        if (definitionId is not { } definition)
            return new DoseLimits(null, null, null, null, null);

        var rules = await dbContext.MedicationDoseRules.AsNoTracking()
            .Where(r => r.IsActive && r.MedicationDefinitionId == definition)
            .ToListAsync(cancellationToken);

        // A rule written in another dose unit cannot judge this order: 10 of something is not 10 of
        // something else, and converting silently is how a decimal point goes missing.
        var applicable = rules
            .Where(r => r.AppliesTo(order.Route, ageYears))
            .Where(r => r.DoseUnitItemId is null || r.DoseUnitItemId == order.DoseUnitItemId)
            .ToList();

        if (applicable.Count == 0)
            return new DoseLimits(null, null, null, null, null);

        return new DoseLimits(
            Strictest(applicable.Select(r => r.MaxSingleDosePerKg)),
            Strictest(applicable.Select(r => r.MaxDosePerKgPerDay)),
            Strictest(applicable.Select(r => r.MaxSingleDosePerBsa)),
            Strictest(applicable.Select(r => r.MaxSingleDose)),
            string.Join(", ", applicable.Select(r => r.Source).Distinct()));
    }

    /// <summary>Where two rules disagree, the lower ceiling stands. A dose rule is a maximum, not an opinion to average.</summary>
    private static decimal? Strictest(IEnumerable<decimal?> limits)
    {
        decimal? strictest = null;

        foreach (var limit in limits)
        {
            if (limit is { } value && (strictest is null || value < strictest))
                strictest = value;
        }

        return strictest;
    }

    private static string? Describe(DoseCheckOutcome outcome, string? source) => outcome switch
    {
        DoseCheckOutcome.Exceeded => $"The ordered dose is above a limit set by {source ?? "the dose rules"}.",
        DoseCheckOutcome.CannotEvaluate => $"A limit from {source ?? "the dose rules"} applies but could not be checked: a weight, a body surface area or the number of doses a day is missing.",
        DoseCheckOutcome.Within => $"Inside every limit set by {source ?? "the dose rules"}.",
        _ => null,
    };

    private sealed record DoseLimits(
        decimal? MaxPerKg, decimal? MaxPerKgPerDay, decimal? MaxPerBsa, decimal? MaxSingleDose, string? Source);
}

/// <summary>The facility an order belongs to, by way of its pharmacy location's warehouse.</summary>
public static class PharmacyFacilityLocator
{
    public static Task<Guid?> OfLocationAsync(
        IApplicationDbContext dbContext, Guid? pharmacyLocationId, CancellationToken cancellationToken) =>
        pharmacyLocationId is not { } locationId
            ? Task.FromResult<Guid?>(null)
            : dbContext.PharmacyLocations.AsNoTracking()
                .Where(l => l.Id == locationId)
                .Select(l => dbContext.Warehouses.Where(w => w.Id == l.WarehouseId).Select(w => w.FacilityId).FirstOrDefault())
                .FirstOrDefaultAsync(cancellationToken);
}

/// <summary>
/// Reads the chart, resolves the facility's freshness policy for the order's risk class, and
/// evaluates the parameters against it. One call, because every caller that wants the parameters
/// wants them judged by the same policy the verification gate uses.
/// </summary>
public interface IPatientParameterEvaluator
{
    Task<PatientParametersDto> ForOrderAsync(PharmacyOrder order, DateTimeOffset now, CancellationToken cancellationToken);
}

public sealed class PatientParameterEvaluator(IApplicationDbContext dbContext, IOptions<PharmacyOptions> options)
    : IPatientParameterEvaluator
{
    public Task<PatientParametersDto> ForOrderAsync(
        PharmacyOrder order, DateTimeOffset now, CancellationToken cancellationToken) =>
        PatientParameterEvaluation.ForOrderAsync(dbContext, options.Value, order, now, cancellationToken);
}

/// <summary>
/// The same evaluation as a static call. The verification handler needs it and already takes six
/// constructor arguments; a seventh would be a change to every test that builds one, which is a lot
/// of churn to pay for an indirection nothing substitutes.
/// </summary>
public static class PatientParameterEvaluation
{
    public static async Task<PatientParametersDto> ForOrderAsync(
        IApplicationDbContext dbContext,
        PharmacyOptions options,
        PharmacyOrder order,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var concept = order.MedicationConceptId is { } conceptId
            ? await dbContext.MedicationConcepts.AsNoTracking()
                .Where(c => c.Id == conceptId)
                .Select(c => new { c.RequiresRenalAdjustment, c.RequiresHepaticAdjustment })
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        var facilityId = await PharmacyFacilityLocator.OfLocationAsync(dbContext, order.PharmacyLocationId, cancellationToken);

        var riskClass = await ParameterRiskClassifier.ForOrderAsync(
            dbContext, order.MedicationConceptId, order.PatientId, now,
            options.ParameterMaxAge.PaediatricUnderYears, cancellationToken);

        var resolved = await new PatientParameterPolicyResolver(dbContext, Options.Create(options))
            .ResolveAllAsync(facilityId, cancellationToken);

        var policy = resolved[riskClass];

        return await PatientParametersReader.ReadAsync(
            dbContext, order.PatientId,
            concept?.RequiresRenalAdjustment ?? false,
            concept?.RequiresHepaticAdjustment ?? false,
            now, policy.MaxAge, cancellationToken,
            policy.RenalMethod, riskClass, policy.AllowStaleOverride);
    }
}

// ---- Queries and commands ----------------------------------------------------------------------

/// <summary>The calculations recorded against an order, newest first (spec §20).</summary>
public sealed record OrderDoseCalculationsQuery(Guid PharmacyOrderId)
    : IQuery<Result<IReadOnlyList<DoseCalculationDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:dose-calculations:read";
}

public sealed class OrderDoseCalculationsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<OrderDoseCalculationsQuery, Result<IReadOnlyList<DoseCalculationDto>>>
{
    public async Task<Result<IReadOnlyList<DoseCalculationDto>>> Handle(
        OrderDoseCalculationsQuery request, CancellationToken cancellationToken)
    {
        // Materialised before ordering: SQLite cannot ORDER BY a DateTimeOffset.
        var rows = await dbContext.DoseCalculations.AsNoTracking()
            .Where(c => c.PharmacyOrderId == request.PharmacyOrderId)
            .Select(c => new
            {
                Calculation = c,
                Name = dbContext.AppUsers.Where(u => u.Id == c.CalculatedByUserId)
                    .Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var dtos = rows
            .OrderByDescending(r => r.Calculation.CalculatedAt)
            .Select(r => Map(r.Calculation, r.Name))
            .ToList();

        return Result.Success<IReadOnlyList<DoseCalculationDto>>(dtos);
    }

    internal static DoseCalculationDto Map(DoseCalculation c, string? calculatedByName) => new(
        c.Id, c.PharmacyOrderId, c.PharmacyVerificationId, c.CalculatedAt, c.CalculatedByUserId,
        calculatedByName ?? string.Empty,
        c.AgeYears, c.BiologicalSex, c.WeightKg, c.HeightCm, c.SerumCreatinineMgDl, c.BodySurfaceAreaM2, c.InputsFresh,
        c.RenalMethod, c.RenalMethodVersion, c.RenalFunctionMlMin,
        c.DosePerKg, c.MaxDosePerKg, c.DosePerKgPerDay, c.MaxDosePerKgPerDay, c.DosePerBsa, c.MaxDosePerBsa,
        c.MaxSingleDose, c.PaediatricOutcome,
        c.ConcentrationMgPerMl, c.TotalVolumeMl, c.DurationMinutes, c.RateMlPerHour, c.Notes);
}

/// <summary>
/// Runs the calculations for an order and keeps the result (spec §20). Called from the order-review
/// card, where the pharmacist supplies the frequency and the infusion's volume and duration; the
/// verification records its own alongside the signature.
/// </summary>
public sealed record RecordDoseCalculationCommand(
    Guid PharmacyOrderId,
    int? DosesPerDay = null,
    decimal? TotalVolumeMl = null,
    int? DurationMinutes = null) : ICommand<Result<DoseCalculationDto>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:dose-calculations:record";

    public string EntityName => "DoseCalculation";

    public string? EntityId => PharmacyOrderId.ToString();

    public string? Summary => $"Dose safety calculated for pharmacy order {PharmacyOrderId}";
}

public sealed class RecordDoseCalculationCommandValidator : AbstractValidator<RecordDoseCalculationCommand>
{
    public RecordDoseCalculationCommandValidator()
    {
        RuleFor(x => x.PharmacyOrderId).NotEmpty();
        RuleFor(x => x.DosesPerDay).InclusiveBetween(1, 48).When(x => x.DosesPerDay is not null);
        RuleFor(x => x.TotalVolumeMl).GreaterThan(0).LessThanOrEqualTo(10000).When(x => x.TotalVolumeMl is not null);
        RuleFor(x => x.DurationMinutes).InclusiveBetween(1, 1440).When(x => x.DurationMinutes is not null);
    }
}

public sealed class RecordDoseCalculationCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider clock,
    IPatientParameterEvaluator parameters)
    : IRequestHandler<RecordDoseCalculationCommand, Result<DoseCalculationDto>>
{
    public async Task<Result<DoseCalculationDto>> Handle(
        RecordDoseCalculationCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<DoseCalculationDto>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var order = await dbContext.PharmacyOrders.AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == request.PharmacyOrderId, cancellationToken);

        if (order is null)
            return Result.Failure<DoseCalculationDto>(Error.NotFound("PharmacyOrder.NotFound", "The requested pharmacy order does not exist."));

        var now = clock.UtcNow;
        var evaluated = await parameters.ForOrderAsync(order, now, cancellationToken);

        var calculation = await DoseCalculationService.ComputeAsync(
            dbContext, order, evaluated,
            new DoseCalculationInputs(request.DosesPerDay, request.TotalVolumeMl, request.DurationMinutes),
            userId, now, cancellationToken);

        await unitOfWork.Repository<DoseCalculation>().AddAsync(calculation, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var name = await dbContext.AppUsers.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.Name.FirstName + " " + u.Name.LastName)
            .FirstOrDefaultAsync(cancellationToken);

        return Result.Success(OrderDoseCalculationsQueryHandler.Map(calculation, name));
    }
}
