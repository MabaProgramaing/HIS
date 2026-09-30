using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.HighAlert;

/// <summary>
/// What a search result has to say about one medicine that is confusable with another (spec §21;
/// HIS-086): how to write it, and which other medicine a user might have meant.
/// </summary>
public sealed record LasaAdvisoryDto(
    Guid MedicationConceptId,
    Guid LasaGroupId,
    string LasaGroupCode,
    string GroupName,
    /// <summary>The approved tall-man form, or the plain name where nothing is approved.</summary>
    string DisplayName,
    string? TallManName,
    bool IsApproved,
    /// <summary>The others in the group -- the "did you mean X, not Y" list.</summary>
    IReadOnlyList<LasaGroupMemberDto> ConfusableWith);

/// <summary>
/// The look-alike advisories for a set of medicines. One call for a whole page of search results,
/// because a per-row round trip would make an autocomplete unusable.
/// </summary>
public interface ILasaAdvisoryReader
{
    Task<IReadOnlyDictionary<Guid, LasaAdvisoryDto>> ForConceptsAsync(
        IReadOnlyCollection<Guid> medicationConceptIds, DateOnly onDate, Guid? facilityId, CancellationToken cancellationToken);
}

public sealed class LasaAdvisoryReader(IApplicationDbContext dbContext) : ILasaAdvisoryReader
{
    public async Task<IReadOnlyDictionary<Guid, LasaAdvisoryDto>> ForConceptsAsync(
        IReadOnlyCollection<Guid> medicationConceptIds, DateOnly onDate, Guid? facilityId, CancellationToken cancellationToken)
    {
        if (medicationConceptIds.Count == 0)
            return new Dictionary<Guid, LasaAdvisoryDto>();

        var ids = medicationConceptIds.Distinct().ToList();

        // The groups any of these medicines belong to, then every member of those groups -- the
        // second read is what makes the "not this one" list possible.
        var groupIds = await dbContext.LasaGroupMembers.AsNoTracking()
            .Where(m => ids.Contains(m.MedicationConceptId))
            .Select(m => m.LasaGroupId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (groupIds.Count == 0)
            return new Dictionary<Guid, LasaAdvisoryDto>();

        var groups = await dbContext.LasaGroups.AsNoTracking()
            .Where(g => groupIds.Contains(g.Id)
                        && g.IsActive
                        && g.EffectiveFrom <= onDate
                        && (g.EffectiveTo == null || g.EffectiveTo >= onDate)
                        && (g.FacilityId == null || g.FacilityId == facilityId))
            .ToListAsync(cancellationToken);

        if (groups.Count == 0)
            return new Dictionary<Guid, LasaAdvisoryDto>();

        var liveGroupIds = groups.Select(g => g.Id).ToList();

        var members = await dbContext.LasaGroupMembers.AsNoTracking()
            .Where(m => liveGroupIds.Contains(m.LasaGroupId))
            .Select(m => new
            {
                m.LasaGroupId,
                m.MedicationConceptId,
                m.TallManName,
                m.DisplayOrder,
                Concept = dbContext.MedicationConcepts.Where(c => c.Id == m.MedicationConceptId)
                    .Select(c => new { c.Code, c.GenericNameEn, c.GenericNameAr })
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var advisories = new Dictionary<Guid, LasaAdvisoryDto>();

        foreach (var group in groups)
        {
            var groupMembers = members.Where(m => m.LasaGroupId == group.Id).ToList();

            foreach (var member in groupMembers.Where(m => ids.Contains(m.MedicationConceptId)))
            {
                // A medicine in two live groups keeps the first: a second advisory would put two
                // "did you mean" panels on one row, which is how a warning stops being read.
                if (advisories.ContainsKey(member.MedicationConceptId))
                    continue;

                advisories[member.MedicationConceptId] = new LasaAdvisoryDto(
                    member.MedicationConceptId,
                    group.Id,
                    group.Code,
                    group.NameEn,
                    TallManRendering.DisplayNameFor(member.Concept?.GenericNameEn ?? string.Empty, member.TallManName, group.IsApproved),
                    group.IsApproved ? member.TallManName : null,
                    group.IsApproved,
                    groupMembers
                        .Where(other => other.MedicationConceptId != member.MedicationConceptId)
                        .OrderBy(other => other.DisplayOrder)
                        .Select(other => new LasaGroupMemberDto(
                            other.MedicationConceptId,
                            other.Concept?.Code ?? string.Empty,
                            other.Concept?.GenericNameEn ?? string.Empty,
                            other.Concept?.GenericNameAr,
                            other.TallManName,
                            TallManRendering.DisplayNameFor(other.Concept?.GenericNameEn ?? string.Empty, other.TallManName, group.IsApproved),
                            other.DisplayOrder))
                        .ToList());
            }
        }

        return advisories;
    }
}

/// <summary>
/// The advisories for a set of medicines, for a search result list or a product picker (spec §21).
/// </summary>
[CrossFacilityByDesign(
    "FacilityId selects WHOSE policy to read, not which rows of a shared list to show. A pharmacist opening another site's configuration is doing configuration, gated by the same permission as the save alongside it.")]
public sealed record LasaAdvisoriesQuery(IReadOnlyList<Guid> MedicationConceptIds, Guid? FacilityId = null)
    : IQuery<Result<IReadOnlyList<LasaAdvisoryDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:medications:read";
}

public sealed class LasaAdvisoriesQueryValidator : AbstractValidator<LasaAdvisoriesQuery>
{
    public LasaAdvisoriesQueryValidator()
    {
        RuleFor(x => x.MedicationConceptIds).NotEmpty().Must(ids => ids.Count <= 200)
            .WithMessage("Ask about at most 200 medicines at once.");
    }
}

public sealed class LasaAdvisoriesQueryHandler(ILasaAdvisoryReader reader, IDateTimeProvider clock)
    : IRequestHandler<LasaAdvisoriesQuery, Result<IReadOnlyList<LasaAdvisoryDto>>>
{
    public async Task<Result<IReadOnlyList<LasaAdvisoryDto>>> Handle(
        LasaAdvisoriesQuery request, CancellationToken cancellationToken)
    {
        var advisories = await reader.ForConceptsAsync(
            request.MedicationConceptIds,
            DateOnly.FromDateTime(clock.UtcNow.UtcDateTime),
            request.FacilityId,
            cancellationToken);

        return Result.Success<IReadOnlyList<LasaAdvisoryDto>>(advisories.Values.ToList());
    }
}

/// <summary>
/// Whether a medicine is in a live look-alike group, for the dispensing path. Static because the
/// finalize handler already holds the context and a second injected service on that constructor
/// would ripple through every test that builds it.
/// </summary>
public static class LasaGate
{
    public static async Task<IReadOnlySet<Guid>> LiveLookAlikeConceptsAsync(
        IApplicationDbContext dbContext,
        IReadOnlyCollection<Guid> medicationConceptIds,
        DateOnly onDate,
        Guid? facilityId,
        CancellationToken cancellationToken)
    {
        if (medicationConceptIds.Count == 0)
            return new HashSet<Guid>();

        var ids = medicationConceptIds.Distinct().ToList();

        var matches = await dbContext.LasaGroupMembers.AsNoTracking()
            .Where(m => ids.Contains(m.MedicationConceptId)
                        && dbContext.LasaGroups.Any(
                            g => g.Id == m.LasaGroupId
                                 && g.IsActive
                                 && g.EffectiveFrom <= onDate
                                 && (g.EffectiveTo == null || g.EffectiveTo >= onDate)
                                 && (g.FacilityId == null || g.FacilityId == facilityId)))
            .Select(m => m.MedicationConceptId)
            .Distinct()
            .ToListAsync(cancellationToken);

        return matches.ToHashSet();
    }
}
