using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Cds;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record CdsRuleDto(
    Guid? Id,
    Guid? FacilityId,
    CdsRuleKind Kind,
    VerificationIssueSeverity Severity,
    bool IsInterruptive,
    int Version,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    string Source,
    string? Notes,
    /// <summary>Where the rule in force came from: the facility's own row, the enterprise's, or the built-in.</summary>
    string ScopeSource);

public sealed record VerificationRuleEvaluationDto(
    Guid Id,
    CdsRuleKind Kind,
    string RuleSource,
    string? RuleVersion,
    int? CdsRuleVersion,
    VerificationIssueSeverity Severity,
    bool WasInterruptive,
    bool WasOverridden);

/// <summary>
/// Which governed kind a pharmacist's own finding belongs to (spec §17; HIS-087). The catalogue
/// governs presentation for both -- a finding a pharmacist raised by hand is the same kind of thing
/// as one the engine raised, and a hospital that treats interactions as contraindications means it
/// either way.
/// </summary>
public static class CdsRuleKinds
{
    public static CdsRuleKind? ForIssueType(VerificationIssueType issueType) => issueType switch
    {
        VerificationIssueType.Allergy => CdsRuleKind.Allergy,
        VerificationIssueType.DrugInteraction => CdsRuleKind.Interaction,
        VerificationIssueType.DuplicateTherapy => CdsRuleKind.DuplicateTherapy,
        VerificationIssueType.DoseOutOfRange => CdsRuleKind.DoseRange,
        VerificationIssueType.RenalAdjustment or VerificationIssueType.HepaticAdjustment => CdsRuleKind.Renal,
        VerificationIssueType.PediatricDosing => CdsRuleKind.Age,
        VerificationIssueType.PregnancyOrLactation => CdsRuleKind.Pregnancy,
        VerificationIssueType.RouteMismatch => CdsRuleKind.Route,
        VerificationIssueType.MonitoringRequired => CdsRuleKind.Monitoring,
        VerificationIssueType.FormularyRestriction or VerificationIssueType.NonFormulary => CdsRuleKind.Formulary,
        VerificationIssueType.ControlledSubstance => CdsRuleKind.Controlled,
        VerificationIssueType.LasaRisk => CdsRuleKind.LookAlike,
        _ => null,
    };

    /// <summary>
    /// What the finding is actually treated as: never quieter than the pharmacist said, and raised
    /// to the governed severity where this hospital treats the kind more seriously. Lowering it
    /// would let a catalogue setting silence a pharmacist's own judgement, which is the wrong way
    /// round.
    /// </summary>
    public static VerificationIssueSeverity EffectiveSeverity(
        VerificationIssueSeverity raised, VerificationIssueSeverity governed) =>
        governed > raised ? governed : raised;
}

// ---- Resolver ----------------------------------------------------------------------------------

public interface ICdsRuleResolver
{
    /// <summary>
    /// The rule in force for every kind on a date: the facility's row, then the enterprise's, then
    /// the built-in. One call, because a verification evaluates several kinds at once.
    /// </summary>
    Task<IReadOnlyDictionary<CdsRuleKind, CdsRuleDto>> ResolveAllAsync(
        Guid? facilityId, DateOnly onDate, CancellationToken cancellationToken);
}

public sealed class CdsRuleResolver(IApplicationDbContext dbContext) : ICdsRuleResolver
{
    /// <summary>What the built-in rules say they came from, so an evaluation always names a source.</summary>
    public const string BuiltInSource = "Built-in";

    public async Task<IReadOnlyDictionary<CdsRuleKind, CdsRuleDto>> ResolveAllAsync(
        Guid? facilityId, DateOnly onDate, CancellationToken cancellationToken)
    {
        var rows = await dbContext.CdsRules.AsNoTracking()
            .Where(r => r.IsActive
                        && r.EffectiveFrom <= onDate
                        && (r.EffectiveTo == null || r.EffectiveTo >= onDate)
                        && (r.FacilityId == null || r.FacilityId == facilityId))
            .ToListAsync(cancellationToken);

        var resolved = new Dictionary<CdsRuleKind, CdsRuleDto>();

        foreach (var kind in Enum.GetValues<CdsRuleKind>())
        {
            // The newest version wins within a scope, and a facility's own row beats the shared one.
            var row = rows.Where(r => r.Kind == kind && facilityId is not null && r.FacilityId == facilityId)
                          .OrderByDescending(r => r.Version).FirstOrDefault()
                      ?? rows.Where(r => r.Kind == kind && r.FacilityId == null)
                          .OrderByDescending(r => r.Version).FirstOrDefault();

            if (row is null)
            {
                var (severity, interruptive) = CdsRule.BuiltIn(kind);

                resolved[kind] = new CdsRuleDto(
                    null, null, kind, severity, interruptive, 0, onDate, null, BuiltInSource, null, "BuiltIn");

                continue;
            }

            resolved[kind] = new CdsRuleDto(
                row.Id, row.FacilityId, kind, row.Severity, row.IsInterruptive, row.Version,
                row.EffectiveFrom, row.EffectiveTo, row.Source, row.Notes,
                row.FacilityId is null ? "Enterprise" : "Facility");
        }

        return resolved;
    }
}

// ---- Queries and commands ------------------------------------------------------------------------

/// <summary>The rules in force, for the governance screen and for anything that wants to explain a finding.</summary>
[CrossFacilityByDesign(
    "FacilityId selects WHOSE policy to read, not which rows of a shared list to show. A pharmacist opening another site's configuration is doing configuration, gated by the same permission as the save alongside it.")]
public sealed record CdsRulesQuery(Guid? FacilityId = null)
    : IQuery<Result<IReadOnlyList<CdsRuleDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:cds:read";
}

public sealed class CdsRulesQueryHandler(ICdsRuleResolver resolver, IDateTimeProvider clock)
    : IRequestHandler<CdsRulesQuery, Result<IReadOnlyList<CdsRuleDto>>>
{
    public async Task<Result<IReadOnlyList<CdsRuleDto>>> Handle(
        CdsRulesQuery request, CancellationToken cancellationToken)
    {
        var rules = await resolver.ResolveAllAsync(
            request.FacilityId, DateOnly.FromDateTime(clock.UtcNow.UtcDateTime), cancellationToken);

        return Result.Success<IReadOnlyList<CdsRuleDto>>(rules.Values.OrderBy(r => r.Kind).ToList());
    }
}

/// <summary>
/// Changes how a kind of finding is presented here (spec §17). Never an edit in place: the rule in
/// force is closed the day before the new one starts and the successor is the next version, so a
/// verification signed under the old rule stays explicable against it.
/// </summary>
[CrossFacilityByDesign(
    "FacilityId names the facility this record is written FOR, not a filter on a read. Scoping it would silently redirect the write to the caller's own site rather than narrow a result set, which is a different and worse failure than over-disclosure. Who may write for another facility is answered by the permission on this request.")]
public sealed record SaveCdsRuleCommand(
    CdsRuleKind Kind,
    VerificationIssueSeverity Severity,
    bool IsInterruptive,
    Guid? FacilityId = null,
    string Source = "EMR-CDS",
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:cds:govern";

    public string EntityName => "CdsRule";

    public string? EntityId => FacilityId?.ToString();

    public string? Summary => $"{Kind} presented as {Severity}, interruptive: {IsInterruptive}";
}

public sealed class SaveCdsRuleCommandValidator : AbstractValidator<SaveCdsRuleCommand>
{
    public SaveCdsRuleCommandValidator()
    {
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.Severity).IsInEnum();
        RuleFor(x => x.Source).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public sealed class SaveCdsRuleCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<SaveCdsRuleCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SaveCdsRuleCommand request, CancellationToken cancellationToken)
    {
        if (request.FacilityId is { } facilityId
            && !await dbContext.Facilities.AsNoTracking().AnyAsync(f => f.Id == facilityId, cancellationToken))
        {
            return Result.Failure<Guid>(Error.NotFound("Facility.NotFound", "The requested facility does not exist."));
        }

        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        var current = await dbContext.CdsRules
            .Where(r => r.Kind == request.Kind && r.FacilityId == request.FacilityId && r.IsActive)
            .OrderByDescending(r => r.Version)
            .FirstOrDefaultAsync(cancellationToken);

        CdsRule rule;

        try
        {
            if (current is null)
            {
                rule = CdsRule.Create(
                    request.Kind, request.Severity, request.IsInterruptive, today, request.Source,
                    request.FacilityId, notes: request.Notes);
            }
            else if (current.EffectiveFrom >= today)
            {
                // Changed again the same day it started: amend in place rather than leaving a
                // zero-length version nobody ever verified under.
                rule = current;
                rule.Deactivate();

                rule = CdsRule.Create(
                    request.Kind, request.Severity, request.IsInterruptive, today, request.Source,
                    request.FacilityId, current.Version, notes: request.Notes);
            }
            else
            {
                rule = current.SupersedeWith(request.Severity, request.IsInterruptive, today, request.Notes);
            }
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("CdsRule.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("CdsRule.InvalidSupersession", ex.Message));
        }

        if (!ReferenceEquals(rule, current))
            dbContext.CdsRules.Add(rule);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(rule.Id);
    }
}

/// <summary>The rules one verification was judged by, with their versions (spec §17).</summary>
public sealed record VerificationRuleEvaluationsQuery(Guid PharmacyVerificationId)
    : IQuery<Result<IReadOnlyList<VerificationRuleEvaluationDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:verification:read";
}

public sealed class VerificationRuleEvaluationsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<VerificationRuleEvaluationsQuery, Result<IReadOnlyList<VerificationRuleEvaluationDto>>>
{
    public async Task<Result<IReadOnlyList<VerificationRuleEvaluationDto>>> Handle(
        VerificationRuleEvaluationsQuery request, CancellationToken cancellationToken)
    {
        var rows = await dbContext.VerificationRuleEvaluations.AsNoTracking()
            .Where(e => e.PharmacyVerificationId == request.PharmacyVerificationId)
            .OrderBy(e => e.Kind)
            .Select(e => new VerificationRuleEvaluationDto(
                e.Id, e.Kind, e.RuleSource, e.RuleVersion, e.CdsRuleVersion, e.Severity, e.WasInterruptive, e.WasOverridden))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<VerificationRuleEvaluationDto>>(rows);
    }
}
