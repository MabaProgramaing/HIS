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

// ---- The freshness policy, per facility (spec §20, §35; HIS-088) -------------------------------
//
// HIS-055 put the maximum age of each patient parameter in configuration, which made it one setting
// for the whole deployment and made every breach an overridable warning. Two things were wrong with
// that. A hospital group runs facilities with different laboratories and different turnaround, so
// one figure cannot be right everywhere; and an order for a child dosed by weight is not the same
// risk as an adult's paracetamol, so one answer to "may I sign anyway?" cannot be right for both.
//
// The entity is the per-facility rule; this resolver takes the facility's row, then the enterprise
// row, then the configured figure as the built-in -- so a facility that configures nothing behaves
// exactly as it did before HIS-088.

/// <summary>The policy in force for one risk class, with where it came from.</summary>
/// <param name="MaxAge">The parameter ages to evaluate against, in the shape the evaluator already takes.</param>
/// <param name="AllowStaleOverride">False means refuse: a stale parameter cannot be signed past, whatever permission the pharmacist holds.</param>
public sealed record EffectiveParameterPolicyDto(
    Guid? Id,
    Guid? FacilityId,
    ParameterRiskClass RiskClass,
    ParameterMaxAgeOptions MaxAge,
    bool AllowStaleOverride,
    RenalFunctionMethod RenalMethod,
    string ScopeSource);

public interface IPatientParameterPolicyResolver
{
    /// <summary>The policy in force for every risk class: the facility's row, then the enterprise's, then the built-in.</summary>
    Task<IReadOnlyDictionary<ParameterRiskClass, EffectiveParameterPolicyDto>> ResolveAllAsync(
        Guid? facilityId, CancellationToken cancellationToken);
}

public sealed class PatientParameterPolicyResolver(IApplicationDbContext dbContext, IOptions<PharmacyOptions> options)
    : IPatientParameterPolicyResolver
{
    public const string BuiltInScope = "BuiltIn";

    public async Task<IReadOnlyDictionary<ParameterRiskClass, EffectiveParameterPolicyDto>> ResolveAllAsync(
        Guid? facilityId, CancellationToken cancellationToken)
    {
        var rows = await dbContext.PatientParameterFreshnessPolicies.AsNoTracking()
            .Where(p => p.IsActive && (p.FacilityId == null || p.FacilityId == facilityId))
            .ToListAsync(cancellationToken);

        var configured = options.Value.ParameterMaxAge;
        var resolved = new Dictionary<ParameterRiskClass, EffectiveParameterPolicyDto>();

        foreach (var riskClass in Enum.GetValues<ParameterRiskClass>())
        {
            var row = rows.FirstOrDefault(p => p.RiskClass == riskClass && facilityId is not null && p.FacilityId == facilityId)
                      ?? rows.FirstOrDefault(p => p.RiskClass == riskClass && p.FacilityId == null);

            resolved[riskClass] = row is null
                ? new EffectiveParameterPolicyDto(
                    null, null, riskClass, configured,
                    PatientParameterFreshnessPolicy.BuiltInAllowStaleOverride(riskClass),
                    PatientParameterFreshnessPolicy.BuiltInRenalMethod,
                    BuiltInScope)
                : new EffectiveParameterPolicyDto(
                    row.Id, row.FacilityId, riskClass,
                    new ParameterMaxAgeOptions
                    {
                        // A configured row states one weight age for the class it governs, and the
                        // class already knows whether this is a child's order; carrying the adult and
                        // paediatric figures separately here would ask the same question twice.
                        WeightAdultDays = row.WeightMaxAgeDays,
                        WeightPaediatricDays = row.WeightMaxAgeDays,
                        CreatinineDays = row.CreatinineMaxAgeDays,
                        HepaticDays = row.HepaticMaxAgeDays,
                        PaediatricUnderYears = configured.PaediatricUnderYears,
                    },
                    row.AllowStaleOverride,
                    row.RenalMethod,
                    row.FacilityId is null ? "Enterprise" : "Facility");
        }

        return resolved;
    }
}

/// <summary>
/// Which risk class an order falls in (spec §20). An order is often several of these at once -- a
/// high-alert infusion, for a child, of a renally cleared drug -- and the strictest wins, which is
/// what ranking the enum buys.
/// </summary>
public static class ParameterRiskClassifier
{
    public static ParameterRiskClass ClassOf(
        bool isHighAlert, bool isHazardous, bool isPaediatric, bool requiresRenalAdjustment, bool requiresHepaticAdjustment)
    {
        if (isHighAlert || isHazardous)
            return ParameterRiskClass.HighAlert;

        if (isPaediatric)
            return ParameterRiskClass.Paediatric;

        if (requiresRenalAdjustment)
            return ParameterRiskClass.RenalAdjusted;

        if (requiresHepaticAdjustment)
            return ParameterRiskClass.HepaticAdjusted;

        return ParameterRiskClass.Standard;
    }

    /// <summary>
    /// The class for an order, read from the catalogue and the patient's age. Age is asked here
    /// because the configured paediatric threshold is what decides whether this is a child.
    /// </summary>
    public static async Task<ParameterRiskClass> ForOrderAsync(
        IApplicationDbContext dbContext,
        Guid? medicationConceptId,
        Guid patientId,
        DateTimeOffset now,
        int paediatricUnderYears,
        CancellationToken cancellationToken)
    {
        var concept = medicationConceptId is { } conceptId
            ? await dbContext.MedicationConcepts.AsNoTracking()
                .Where(c => c.Id == conceptId)
                .Select(c => new { c.IsHighAlert, c.IsHazardous, c.RequiresRenalAdjustment, c.RequiresHepaticAdjustment })
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        var dateOfBirth = await dbContext.Patients.AsNoTracking()
            .Where(p => p.Id == patientId)
            .Select(p => (DateOnly?)p.DateOfBirth)
            .FirstOrDefaultAsync(cancellationToken);

        var paediatric = dateOfBirth is { } dob
            && AgeYears(dob, DateOnly.FromDateTime(now.UtcDateTime)) < paediatricUnderYears;

        return ClassOf(
            concept?.IsHighAlert ?? false,
            concept?.IsHazardous ?? false,
            paediatric,
            concept?.RequiresRenalAdjustment ?? false,
            concept?.RequiresHepaticAdjustment ?? false);
    }

    internal static int AgeYears(DateOnly dateOfBirth, DateOnly today)
    {
        var years = today.Year - dateOfBirth.Year;

        if (today < dateOfBirth.AddYears(years))
            years--;

        return Math.Max(years, 0);
    }
}

// ---- Queries and commands ----------------------------------------------------------------------

/// <summary>The freshness policy in force for every risk class, for the governance screen.</summary>
[CrossFacilityByDesign(
    "FacilityId selects WHOSE policy to read, not which rows of a shared list to show. A pharmacist opening another site's configuration is doing configuration, gated by the same permission as the save alongside it.")]
public sealed record ParameterPoliciesQuery(Guid? FacilityId = null)
    : IQuery<Result<IReadOnlyList<EffectiveParameterPolicyDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:dose-calculations:read";
}

public sealed class ParameterPoliciesQueryHandler(IPatientParameterPolicyResolver resolver)
    : IRequestHandler<ParameterPoliciesQuery, Result<IReadOnlyList<EffectiveParameterPolicyDto>>>
{
    public async Task<Result<IReadOnlyList<EffectiveParameterPolicyDto>>> Handle(
        ParameterPoliciesQuery request, CancellationToken cancellationToken)
    {
        var policies = await resolver.ResolveAllAsync(request.FacilityId, cancellationToken);

        return Result.Success<IReadOnlyList<EffectiveParameterPolicyDto>>(
            policies.Values.OrderBy(p => p.RiskClass).ToList());
    }
}

/// <summary>Sets one class's rule for one facility (spec §20, §35).</summary>
[CrossFacilityByDesign(
    "FacilityId names the facility this record is written FOR, not a filter on a read. Scoping it would silently redirect the write to the caller's own site rather than narrow a result set, which is a different and worse failure than over-disclosure. Who may write for another facility is answered by the permission on this request.")]
public sealed record SaveParameterPolicyCommand(
    ParameterRiskClass RiskClass,
    int WeightMaxAgeDays,
    int CreatinineMaxAgeDays,
    int HepaticMaxAgeDays,
    bool AllowStaleOverride,
    RenalFunctionMethod RenalMethod = RenalFunctionMethod.CockcroftGault,
    Guid? FacilityId = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:parameter-policy:govern";

    public string EntityName => "PatientParameterFreshnessPolicy";

    public string? EntityId => FacilityId?.ToString();

    public string? Summary =>
        $"{RiskClass}: weight {WeightMaxAgeDays}d, creatinine {CreatinineMaxAgeDays}d, hepatic {HepaticMaxAgeDays}d, "
        + $"renal function by {RenalMethod}, stale override {(AllowStaleOverride ? "allowed" : "refused")}";
}

public sealed class SaveParameterPolicyCommandValidator : AbstractValidator<SaveParameterPolicyCommand>
{
    public SaveParameterPolicyCommandValidator()
    {
        RuleFor(x => x.RiskClass).IsInEnum();
        RuleFor(x => x.RenalMethod).IsInEnum();
        RuleFor(x => x.WeightMaxAgeDays).InclusiveBetween(1, 365);
        RuleFor(x => x.CreatinineMaxAgeDays).InclusiveBetween(1, 365);
        RuleFor(x => x.HepaticMaxAgeDays).InclusiveBetween(1, 365);
    }
}

public sealed class SaveParameterPolicyCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SaveParameterPolicyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SaveParameterPolicyCommand request, CancellationToken cancellationToken)
    {
        if (request.FacilityId is { } facilityId
            && !await dbContext.Facilities.AsNoTracking().AnyAsync(f => f.Id == facilityId, cancellationToken))
        {
            return Result.Failure<Guid>(Error.NotFound("Facility.NotFound", "The requested facility does not exist."));
        }

        var existing = await dbContext.PatientParameterFreshnessPolicies
            .FirstOrDefaultAsync(
                p => p.RiskClass == request.RiskClass && p.FacilityId == request.FacilityId && p.IsActive,
                cancellationToken);

        try
        {
            if (existing is null)
            {
                var created = PatientParameterFreshnessPolicy.Create(
                    request.FacilityId, request.RiskClass, request.WeightMaxAgeDays, request.CreatinineMaxAgeDays,
                    request.HepaticMaxAgeDays, request.AllowStaleOverride, request.RenalMethod);

                await unitOfWork.Repository<PatientParameterFreshnessPolicy>().AddAsync(created, cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);

                return Result.Success(created.Id);
            }

            existing.Update(
                request.WeightMaxAgeDays, request.CreatinineMaxAgeDays, request.HepaticMaxAgeDays,
                request.AllowStaleOverride, request.RenalMethod);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PatientParameterPolicy.Invalid", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(existing.Id);
    }
}
