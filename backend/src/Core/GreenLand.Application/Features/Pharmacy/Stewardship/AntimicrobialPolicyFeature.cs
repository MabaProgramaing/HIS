using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Stewardship;

// ---- Antimicrobial stewardship policy (spec §23; HIS-089) ---------------------------------------
//
// Which antimicrobial levels need somebody's approval before a pharmacist signs is a stewardship
// decision, not a formulary one. §6's gate already refuses a non-formulary or restricted medicine
// without an approved request; this adds the level a hospital has chosen to police, which is a local
// judgement -- a hospital with a carbapenem-resistance problem sets it lower than one without.

public sealed record AntimicrobialPolicyDto(
    Guid? Id,
    Guid? FacilityId,
    AntimicrobialRestrictionLevel AuthorizationThreshold,
    int ReviewIntervalDays,
    int MaxDurationDays,
    bool RequireIndication,
    /// <summary>Where the policy in force came from: the facility's row, the enterprise's, or the built-in.</summary>
    string ScopeSource);

public interface IAntimicrobialPolicyResolver
{
    Task<AntimicrobialPolicyDto> ResolveAsync(Guid? facilityId, CancellationToken cancellationToken);
}

public sealed class AntimicrobialPolicyResolver(IApplicationDbContext dbContext) : IAntimicrobialPolicyResolver
{
    public const string BuiltInScope = "BuiltIn";

    public async Task<AntimicrobialPolicyDto> ResolveAsync(Guid? facilityId, CancellationToken cancellationToken)
    {
        var rows = await dbContext.AntimicrobialPolicies.AsNoTracking()
            .Where(p => p.IsActive && (p.FacilityId == null || p.FacilityId == facilityId))
            .ToListAsync(cancellationToken);

        var row = rows.FirstOrDefault(p => facilityId is not null && p.FacilityId == facilityId)
                  ?? rows.FirstOrDefault(p => p.FacilityId == null);

        return row is null
            ? new AntimicrobialPolicyDto(
                null, null,
                AntimicrobialPolicy.BuiltInAuthorizationThreshold,
                AntimicrobialPolicy.BuiltInReviewIntervalDays,
                AntimicrobialPolicy.BuiltInMaxDurationDays,
                RequireIndication: false,
                BuiltInScope)
            : new AntimicrobialPolicyDto(
                row.Id, row.FacilityId, row.AuthorizationThreshold, row.ReviewIntervalDays,
                row.MaxDurationDays, row.RequireIndication,
                row.FacilityId is null ? "Enterprise" : "Facility");
    }
}

/// <summary>
/// The stewardship gate on verification (spec §23). Static for the same reason as the other pharmacy
/// gates: the verification handler's constructor is already long, and a dependency there is a change
/// to every test that builds one.
/// </summary>
public static class AntimicrobialStewardshipGate
{
    /// <summary>
    /// Whether this medicine, at this hospital's threshold, needs an approved authorization before a
    /// pharmacist signs. A medicine that is not an antimicrobial never does, whatever the threshold.
    /// </summary>
    public static bool RequiresAuthorization(AntimicrobialRestrictionLevel level, AntimicrobialRestrictionLevel threshold) =>
        level is not AntimicrobialRestrictionLevel.NotAntimicrobial && level >= threshold;

    public static async Task<AntimicrobialRestrictionLevel> LevelOfAsync(
        IApplicationDbContext dbContext, Guid? medicationConceptId, CancellationToken cancellationToken)
    {
        if (medicationConceptId is not { } conceptId)
            return AntimicrobialRestrictionLevel.NotAntimicrobial;

        return await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => c.Id == conceptId)
            .Select(c => c.AntimicrobialLevel)
            .FirstOrDefaultAsync(cancellationToken);
    }
}

// ---- Queries and commands ----------------------------------------------------------------------
[CrossFacilityByDesign(
    "FacilityId selects WHOSE policy to read, not which rows of a shared list to show. A pharmacist opening another site's configuration is doing configuration, gated by the same permission as the save alongside it.")]

public sealed record AntimicrobialPolicyQuery(Guid? FacilityId = null)
    : IQuery<Result<AntimicrobialPolicyDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:stewardship:read";
}

public sealed class AntimicrobialPolicyQueryHandler(IAntimicrobialPolicyResolver resolver)
    : IRequestHandler<AntimicrobialPolicyQuery, Result<AntimicrobialPolicyDto>>
{
    public async Task<Result<AntimicrobialPolicyDto>> Handle(
        AntimicrobialPolicyQuery request, CancellationToken cancellationToken) =>
        Result.Success(await resolver.ResolveAsync(request.FacilityId, cancellationToken));
}
[CrossFacilityByDesign(
    "FacilityId names the facility this record is written FOR, not a filter on a read. Scoping it would silently redirect the write to the caller's own site rather than narrow a result set, which is a different and worse failure than over-disclosure. Who may write for another facility is answered by the permission on this request.")]

public sealed record SaveAntimicrobialPolicyCommand(
    AntimicrobialRestrictionLevel AuthorizationThreshold,
    int ReviewIntervalDays,
    int MaxDurationDays,
    bool RequireIndication,
    Guid? FacilityId = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:stewardship:govern";

    public string EntityName => "AntimicrobialPolicy";

    public string? EntityId => FacilityId?.ToString();

    public string? Summary =>
        $"Stewardship: approval at {AuthorizationThreshold} and above, review every {ReviewIntervalDays} d, "
        + $"duration ceiling {MaxDurationDays} d, indication {(RequireIndication ? "required" : "optional")}";
}

public sealed class SaveAntimicrobialPolicyCommandValidator : AbstractValidator<SaveAntimicrobialPolicyCommand>
{
    public SaveAntimicrobialPolicyCommandValidator()
    {
        RuleFor(x => x.AuthorizationThreshold).IsInEnum()
            .NotEqual(AntimicrobialRestrictionLevel.NotAntimicrobial)
            .WithMessage("A threshold must name an antimicrobial level.");
        RuleFor(x => x.ReviewIntervalDays).InclusiveBetween(1, 30);
        RuleFor(x => x.MaxDurationDays).InclusiveBetween(1, 365);
    }
}

public sealed class SaveAntimicrobialPolicyCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SaveAntimicrobialPolicyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SaveAntimicrobialPolicyCommand request, CancellationToken cancellationToken)
    {
        if (request.FacilityId is { } facilityId
            && !await dbContext.Facilities.AsNoTracking().AnyAsync(f => f.Id == facilityId, cancellationToken))
        {
            return Result.Failure<Guid>(Error.NotFound("Facility.NotFound", "The requested facility does not exist."));
        }

        var existing = await dbContext.AntimicrobialPolicies
            .FirstOrDefaultAsync(p => p.FacilityId == request.FacilityId && p.IsActive, cancellationToken);

        try
        {
            if (existing is null)
            {
                var created = AntimicrobialPolicy.Create(
                    request.FacilityId, request.AuthorizationThreshold, request.ReviewIntervalDays,
                    request.MaxDurationDays, request.RequireIndication);

                await unitOfWork.Repository<AntimicrobialPolicy>().AddAsync(created, cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);

                return Result.Success(created.Id);
            }

            existing.Update(
                request.AuthorizationThreshold, request.ReviewIntervalDays, request.MaxDurationDays,
                request.RequireIndication);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("AntimicrobialPolicy.Invalid", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(existing.Id);
    }
}

/// <summary>
/// Links a medicine to its oral form (spec §23), which is what lets the worklist ask whether a
/// patient still needs the drip.
/// </summary>
public sealed record LinkOralEquivalentCommand(Guid MedicationConceptId, Guid? OralEquivalentConceptId)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:medications:write";

    public string EntityName => "MedicationConcept";

    public string? EntityId => MedicationConceptId.ToString();

    public string? Summary => OralEquivalentConceptId is null
        ? $"Cleared the oral equivalent of medication concept {MedicationConceptId}"
        : $"Linked medication concept {MedicationConceptId} to oral equivalent {OralEquivalentConceptId}";
}

public sealed class LinkOralEquivalentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<LinkOralEquivalentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(LinkOralEquivalentCommand request, CancellationToken cancellationToken)
    {
        var concept = await dbContext.MedicationConcepts
            .FirstOrDefaultAsync(c => c.Id == request.MedicationConceptId, cancellationToken);

        if (concept is null)
            return Result.Failure<Guid>(Error.NotFound("MedicationConcept.NotFound", "The medication does not exist."));

        if (request.OralEquivalentConceptId is { } oralId
            && !await dbContext.MedicationConcepts.AsNoTracking().AnyAsync(c => c.Id == oralId && c.IsActive, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation(
                "MedicationConcept.OralEquivalentNotFound", "The oral equivalent is not an active medication."));
        }

        try
        {
            concept.LinkOralEquivalent(request.OralEquivalentConceptId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("MedicationConcept.InvalidOralEquivalent", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(concept.Id);
    }
}
