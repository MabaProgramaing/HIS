using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.HighAlert;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record LasaGroupMemberDto(
    Guid MedicationConceptId,
    string MedicationCode,
    string GenericNameEn,
    string? GenericNameAr,
    string? TallManName,
    /// <summary>What a screen should actually print: the tall-man form where approved, the plain name otherwise.</summary>
    string DisplayName,
    int DisplayOrder);

public sealed record LasaGroupDto(
    Guid Id,
    string Code,
    string NameEn,
    string? NameAr,
    Guid? FacilityId,
    Guid? ApprovedByUserId,
    string? ApprovedByName,
    DateOnly? ApprovedOn,
    bool IsApproved,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsActive,
    string? Notes,
    IReadOnlyList<LasaGroupMemberDto> Members);

public sealed record HighAlertPolicyDto(
    Guid? Id,
    Guid? FacilityId,
    HighAlertMedicationClass MedicationClass,
    HighAlertControl Control,
    bool AllowOverride,
    string Source);

public sealed record HighAlertOverrideDto(
    Guid Id,
    Guid DispenseId,
    string DispenseNumber,
    Guid MedicationConceptId,
    string MedicationGenericName,
    Guid PharmacyLocationId,
    string PharmacyLocationName,
    HighAlertMedicationClass MedicationClass,
    HighAlertControl Control,
    Guid ReasonItemId,
    string? ReasonName,
    string? Comment,
    Guid OverriddenByUserId,
    string OverriddenByName,
    DateTimeOffset OverriddenAt);

// ---- Tall-man rendering ------------------------------------------------------------------------

/// <summary>
/// What a look-alike medicine should be called on screen (spec §21; HIS-086).
///
/// The rule is deliberately narrow: the tall-man spelling reaches a screen only from an
/// <em>approved</em> group that is in force today. An unapproved spelling is a new way to get it
/// wrong, and a group that expired is a decision somebody has since withdrawn.
/// </summary>
public static class TallManRendering
{
    public static string DisplayNameFor(string genericName, string? tallManName, bool groupIsApproved) =>
        groupIsApproved && !string.IsNullOrWhiteSpace(tallManName) ? tallManName.Trim() : genericName;
}

// ---- Policy resolver ---------------------------------------------------------------------------

public interface IHighAlertPolicyResolver
{
    /// <summary>The rule in force for one class: facility row → enterprise row → built-in.</summary>
    Task<HighAlertPolicyDto> ResolveAsync(
        Guid? facilityId, HighAlertMedicationClass medicationClass, CancellationToken cancellationToken);

    /// <summary>All four rules at once, for the governance screen and for one dispense's evaluation.</summary>
    Task<IReadOnlyDictionary<HighAlertMedicationClass, HighAlertPolicyDto>> ResolveAllAsync(
        Guid? facilityId, CancellationToken cancellationToken);
}

public sealed class HighAlertPolicyResolver(IApplicationDbContext dbContext) : IHighAlertPolicyResolver
{
    public async Task<HighAlertPolicyDto> ResolveAsync(
        Guid? facilityId, HighAlertMedicationClass medicationClass, CancellationToken cancellationToken)
    {
        var all = await ResolveAllAsync(facilityId, cancellationToken);

        return all[medicationClass];
    }

    public async Task<IReadOnlyDictionary<HighAlertMedicationClass, HighAlertPolicyDto>> ResolveAllAsync(
        Guid? facilityId, CancellationToken cancellationToken)
    {
        var rows = await dbContext.HighAlertPolicies.AsNoTracking()
            .Where(p => p.IsActive && (p.FacilityId == null || p.FacilityId == facilityId))
            .ToListAsync(cancellationToken);

        var resolved = new Dictionary<HighAlertMedicationClass, HighAlertPolicyDto>();

        foreach (var medicationClass in Enum.GetValues<HighAlertMedicationClass>())
        {
            var row = rows.FirstOrDefault(p => p.MedicationClass == medicationClass && p.FacilityId == facilityId && facilityId is not null)
                      ?? rows.FirstOrDefault(p => p.MedicationClass == medicationClass && p.FacilityId == null);

            resolved[medicationClass] = row is null
                ? new HighAlertPolicyDto(
                    null, null, medicationClass, HighAlertPolicy.BuiltInControl(medicationClass),
                    HighAlertPolicy.BuiltInAllowOverride, "BuiltIn")
                : new HighAlertPolicyDto(
                    row.Id, row.FacilityId, medicationClass, row.Control, row.AllowOverride,
                    row.FacilityId is null ? "Enterprise" : "Facility");
        }

        return resolved;
    }
}

// ---- Policy queries and commands -----------------------------------------------------------------
[CrossFacilityByDesign(
    "FacilityId selects WHOSE policy to read, not which rows of a shared list to show. A pharmacist opening another site's configuration is doing configuration, gated by the same permission as the save alongside it.")]

public sealed record GetHighAlertPoliciesQuery(Guid? FacilityId = null)
    : IQuery<Result<IReadOnlyList<HighAlertPolicyDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:high-alert:read";
}

public sealed class GetHighAlertPoliciesQueryHandler(IHighAlertPolicyResolver resolver)
    : IRequestHandler<GetHighAlertPoliciesQuery, Result<IReadOnlyList<HighAlertPolicyDto>>>
{
    public async Task<Result<IReadOnlyList<HighAlertPolicyDto>>> Handle(
        GetHighAlertPoliciesQuery request, CancellationToken cancellationToken)
    {
        var all = await resolver.ResolveAllAsync(request.FacilityId, cancellationToken);

        return Result.Success<IReadOnlyList<HighAlertPolicyDto>>(all.Values.OrderBy(p => p.MedicationClass).ToList());
    }
}
[CrossFacilityByDesign(
    "FacilityId names the facility this record is written FOR, not a filter on a read. Scoping it would silently redirect the write to the caller's own site rather than narrow a result set, which is a different and worse failure than over-disclosure. Who may write for another facility is answered by the permission on this request.")]

public sealed record SaveHighAlertPolicyCommand(
    Guid? FacilityId,
    HighAlertMedicationClass MedicationClass,
    HighAlertControl Control,
    bool AllowOverride) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:high-alert:govern";

    public string EntityName => "HighAlertPolicy";

    public string? EntityId => FacilityId?.ToString();

    public string? Summary => $"{MedicationClass} control set to {Control}";
}

public sealed class SaveHighAlertPolicyCommandValidator : AbstractValidator<SaveHighAlertPolicyCommand>
{
    public SaveHighAlertPolicyCommandValidator()
    {
        RuleFor(x => x.MedicationClass).IsInEnum();
        RuleFor(x => x.Control).IsInEnum();
    }
}

public sealed class SaveHighAlertPolicyCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SaveHighAlertPolicyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SaveHighAlertPolicyCommand request, CancellationToken cancellationToken)
    {
        if (request.FacilityId is { } facilityId
            && !await dbContext.Facilities.AsNoTracking().AnyAsync(f => f.Id == facilityId, cancellationToken))
        {
            return Result.Failure<Guid>(Error.NotFound("Facility.NotFound", "The requested facility does not exist."));
        }

        var existing = await dbContext.HighAlertPolicies
            .FirstOrDefaultAsync(
                p => p.FacilityId == request.FacilityId && p.MedicationClass == request.MedicationClass, cancellationToken);

        try
        {
            if (existing is null)
            {
                existing = HighAlertPolicy.Create(
                    request.FacilityId, request.MedicationClass, request.Control, request.AllowOverride);

                dbContext.HighAlertPolicies.Add(existing);
            }
            else
            {
                existing.Update(request.Control, request.AllowOverride);
            }
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("HighAlertPolicy.Invalid", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(existing.Id);
    }
}

// ---- LASA groups ---------------------------------------------------------------------------------

internal static class LasaGroupReader
{
    internal static async Task<List<LasaGroupDto>> BuildAsync(
        IApplicationDbContext dbContext, IQueryable<LasaGroup> query, CancellationToken cancellationToken)
    {
        var groups = await query.ToListAsync(cancellationToken);

        if (groups.Count == 0)
            return [];

        var ids = groups.Select(g => g.Id).ToList();

        var members = await dbContext.LasaGroupMembers.AsNoTracking()
            .Where(m => ids.Contains(m.LasaGroupId))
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

        var approverIds = groups.Select(g => g.ApprovedByUserId).OfType<Guid>().Distinct().ToList();

        var approvers = await dbContext.AppUsers.AsNoTracking()
            .Where(u => approverIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => $"{u.Name.FirstName} {u.Name.LastName}", cancellationToken);

        return groups
            .Select(g => new LasaGroupDto(
                g.Id,
                g.Code,
                g.NameEn,
                g.NameAr,
                g.FacilityId,
                g.ApprovedByUserId,
                g.ApprovedByUserId is { } approver ? approvers.GetValueOrDefault(approver) : null,
                g.ApprovedOn,
                g.IsApproved,
                g.EffectiveFrom,
                g.EffectiveTo,
                g.IsActive,
                g.Notes,
                members
                    .Where(m => m.LasaGroupId == g.Id)
                    .OrderBy(m => m.DisplayOrder)
                    .ThenBy(m => m.Concept?.GenericNameEn)
                    .Select(m => new LasaGroupMemberDto(
                        m.MedicationConceptId,
                        m.Concept?.Code ?? string.Empty,
                        m.Concept?.GenericNameEn ?? string.Empty,
                        m.Concept?.GenericNameAr,
                        m.TallManName,
                        TallManRendering.DisplayNameFor(m.Concept?.GenericNameEn ?? string.Empty, m.TallManName, g.IsApproved),
                        m.DisplayOrder))
                    .ToList()))
            .ToList();
    }
}
[CrossFacilityByDesign(
    "FacilityId selects WHOSE policy to read, not which rows of a shared list to show. A pharmacist opening another site's configuration is doing configuration, gated by the same permission as the save alongside it.")]

public sealed record LasaGroupsQuery(Guid? FacilityId = null, bool ApprovedOnly = false, int Limit = 200)
    : IQuery<Result<IReadOnlyList<LasaGroupDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:high-alert:read";
}

public sealed class LasaGroupsQueryValidator : AbstractValidator<LasaGroupsQuery>
{
    public LasaGroupsQueryValidator() => RuleFor(x => x.Limit).InclusiveBetween(1, 500);
}

public sealed class LasaGroupsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<LasaGroupsQuery, Result<IReadOnlyList<LasaGroupDto>>>
{
    public async Task<Result<IReadOnlyList<LasaGroupDto>>> Handle(
        LasaGroupsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.LasaGroups.AsNoTracking();

        // Enterprise groups apply everywhere, so a facility's list is its own plus the shared ones.
        if (request.FacilityId is { } facilityId)
            query = query.Where(g => g.FacilityId == null || g.FacilityId == facilityId);

        if (request.ApprovedOnly)
            query = query.Where(g => g.ApprovedByUserId != null && g.IsActive);

        var rows = await LasaGroupReader.BuildAsync(
            dbContext, query.OrderBy(g => g.Code).Take(request.Limit), cancellationToken);

        return Result.Success<IReadOnlyList<LasaGroupDto>>(rows);
    }
}

public sealed record LasaGroupMemberInput(Guid MedicationConceptId, string? TallManName, int DisplayOrder = 0);

/// <summary>
/// Creates or rewrites a look-alike group and its members (spec §21). A rewrite returns an approved
/// group to draft: see <see cref="LasaGroup.Revise"/>.
/// </summary>
[CrossFacilityByDesign(
    "FacilityId names the facility this record is written FOR, not a filter on a read. Scoping it would silently redirect the write to the caller's own site rather than narrow a result set, which is a different and worse failure than over-disclosure. Who may write for another facility is answered by the permission on this request.")]
public sealed record SaveLasaGroupCommand(
    string Code,
    string NameEn,
    DateOnly EffectiveFrom,
    IReadOnlyList<LasaGroupMemberInput> Members,
    Guid? Id = null,
    string? NameAr = null,
    Guid? FacilityId = null,
    DateOnly? EffectiveTo = null,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:high-alert:govern";

    public string EntityName => "LasaGroup";

    public string? EntityId => Id?.ToString();

    public string? Summary => $"Look-alike group {Code} saved";
}

public sealed class SaveLasaGroupCommandValidator : AbstractValidator<SaveLasaGroupCommand>
{
    public SaveLasaGroupCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameAr).MaximumLength(200);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.Members).NotEmpty().Must(m => m.Count >= 2)
            .WithMessage("A look-alike group needs at least two medicines to be confusable.");
        RuleForEach(x => x.Members).ChildRules(member =>
        {
            member.RuleFor(m => m.MedicationConceptId).NotEmpty();
            member.RuleFor(m => m.TallManName).MaximumLength(200);
        });
    }
}

public sealed class SaveLasaGroupCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SaveLasaGroupCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SaveLasaGroupCommand request, CancellationToken cancellationToken)
    {
        var conceptIds = request.Members.Select(m => m.MedicationConceptId).Distinct().ToList();

        var knownConcepts = await dbContext.MedicationConcepts.AsNoTracking()
            .CountAsync(c => conceptIds.Contains(c.Id), cancellationToken);

        if (knownConcepts != conceptIds.Count)
            return Result.Failure<Guid>(Error.Validation("LasaGroup.UnknownMedication", "One of the selected medicines does not exist."));

        LasaGroup group;

        if (request.Id is { } id)
        {
            var existing = await dbContext.LasaGroups
                .Include(g => g.Members)
                .FirstOrDefaultAsync(g => g.Id == id, cancellationToken);

            if (existing is null)
                return Result.Failure<Guid>(Error.NotFound("LasaGroup.NotFound", "The requested group does not exist."));

            if (!string.Equals(existing.Code, request.Code.Trim(), StringComparison.OrdinalIgnoreCase))
                return Result.Failure<Guid>(Error.Validation("LasaGroup.CodeIsFixed", "A group's code cannot change; create a new group instead."));

            try
            {
                existing.Revise(request.NameEn, request.EffectiveFrom, request.NameAr, request.EffectiveTo, request.Notes);
            }
            catch (ArgumentException ex)
            {
                return Result.Failure<Guid>(Error.Validation("LasaGroup.Invalid", ex.Message));
            }
            catch (InvalidOperationException ex)
            {
                return Result.Failure<Guid>(Error.Conflict("LasaGroup.Retired", ex.Message));
            }

            group = existing;

            // Rewriting the membership drops what is no longer in it; the rows are the group's own.
            var keep = conceptIds.ToHashSet();

            foreach (var member in group.Members.Where(m => !keep.Contains(m.MedicationConceptId)).ToList())
                dbContext.LasaGroupMembers.Remove(member);
        }
        else
        {
            try
            {
                group = LasaGroup.Create(
                    request.Code, request.NameEn, request.EffectiveFrom, request.NameAr,
                    request.FacilityId, request.EffectiveTo, request.Notes);
            }
            catch (ArgumentException ex)
            {
                return Result.Failure<Guid>(Error.Validation("LasaGroup.Invalid", ex.Message));
            }

            dbContext.LasaGroups.Add(group);
        }

        var known = group.Members.Select(m => m.MedicationConceptId).ToHashSet();

        foreach (var member in request.Members)
        {
            var isNew = !known.Contains(member.MedicationConceptId);
            var added = group.AddMember(member.MedicationConceptId, member.TallManName, member.DisplayOrder);

            // Ids are assigned in the entity, so a child added to a parent EF is already tracking is
            // inferred as Modified rather than Added; adding it to its own set states the intent.
            if (isNew)
                dbContext.LasaGroupMembers.Add(added);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(group.Id);
    }
}

/// <summary>Signs off the group, which is what lets its tall-man spellings reach a screen.</summary>
public sealed record ApproveLasaGroupCommand(Guid LasaGroupId)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:high-alert:govern";

    public string EntityName => "LasaGroup";

    public string? EntityId => LasaGroupId.ToString();
}

public sealed class ApproveLasaGroupCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<ApproveLasaGroupCommand, Result>
{
    public async Task<Result> Handle(ApproveLasaGroupCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } approverId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var group = await dbContext.LasaGroups
            .Include(g => g.Members)
            .FirstOrDefaultAsync(g => g.Id == request.LasaGroupId, cancellationToken);

        if (group is null)
            return Result.Failure(Error.NotFound("LasaGroup.NotFound", "The requested group does not exist."));

        try
        {
            group.Approve(approverId, DateOnly.FromDateTime(clock.UtcNow.UtcDateTime));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("LasaGroup.NotApprovable", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

/// <summary>
/// Retires a look-alike group: its advisories and tall-man spellings leave every screen from today.
/// The group and its history stay -- a retired group is a decision somebody withdrew, not one that
/// never happened -- and it cannot be revised afterwards; a new group is a new decision.
/// </summary>
public sealed record RetireLasaGroupCommand(Guid LasaGroupId)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:high-alert:govern";

    public string EntityName => "LasaGroup";

    public string? EntityId => LasaGroupId.ToString();

    public string? Summary => "Look-alike group retired";
}

public sealed class RetireLasaGroupCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<RetireLasaGroupCommand, Result>
{
    public async Task<Result> Handle(RetireLasaGroupCommand request, CancellationToken cancellationToken)
    {
        var group = await dbContext.LasaGroups.FirstOrDefaultAsync(g => g.Id == request.LasaGroupId, cancellationToken);

        if (group is null)
            return Result.Failure(Error.NotFound("LasaGroup.NotFound", "The requested group does not exist."));

        if (!group.IsActive)
            return Result.Failure(Error.Conflict("LasaGroup.AlreadyRetired", "The group is already retired."));

        group.Deactivate(DateOnly.FromDateTime(clock.UtcNow.UtcDateTime));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Override report -----------------------------------------------------------------------------

/// <summary>
/// Every control that was required and not performed (spec §21 "reportable override history"). The
/// point of the report is the pattern: one override is a night shift, forty of the same reason at
/// the same location is a policy that does not fit the work.
/// </summary>
public sealed record HighAlertOverrideReportQuery(
    DateOnly? From = null,
    DateOnly? To = null,
    Guid? PharmacyLocationId = null,
    HighAlertMedicationClass? MedicationClass = null,
    int Limit = 500) : IQuery<Result<IReadOnlyList<HighAlertOverrideDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:high-alert:read";
}

public sealed class HighAlertOverrideReportQueryValidator : AbstractValidator<HighAlertOverrideReportQuery>
{
    public HighAlertOverrideReportQueryValidator() => RuleFor(x => x.Limit).InclusiveBetween(1, 2000);
}

public sealed class HighAlertOverrideReportQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<HighAlertOverrideReportQuery, Result<IReadOnlyList<HighAlertOverrideDto>>>
{
    public async Task<Result<IReadOnlyList<HighAlertOverrideDto>>> Handle(
        HighAlertOverrideReportQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.HighAlertOverrides.AsNoTracking();

        if (request.PharmacyLocationId is { } locationId)
            query = query.Where(o => o.PharmacyLocationId == locationId);

        if (request.MedicationClass is { } medicationClass)
            query = query.Where(o => o.MedicationClass == medicationClass);

        var rows = await query
            .Select(o => new
            {
                Override = o,
                DispenseNumber = dbContext.Dispenses.Where(d => d.Id == o.DispenseId).Select(d => d.Number).FirstOrDefault(),
                MedicationName = dbContext.MedicationConcepts.Where(c => c.Id == o.MedicationConceptId)
                    .Select(c => c.GenericNameEn).FirstOrDefault(),
                LocationName = dbContext.PharmacyLocations.Where(l => l.Id == o.PharmacyLocationId)
                    .Select(l => l.NameEn).FirstOrDefault(),
                ReasonName = dbContext.ClinicalCatalogItems.Where(i => i.Id == o.ReasonItemId)
                    .Select(i => i.NameEn).FirstOrDefault(),
                UserName = dbContext.AppUsers.Where(u => u.Id == o.OverriddenByUserId)
                    .Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        // The date window is applied in memory: SQLite cannot compare a DateTimeOffset in SQL, and
        // this is the codebase's convention for that.
        var from = request.From?.ToDateTime(TimeOnly.MinValue);
        var to = request.To?.ToDateTime(TimeOnly.MaxValue);

        var filtered = rows
            .Where(r => from is not { } f || r.Override.OverriddenAt.UtcDateTime >= f)
            .Where(r => to is not { } t || r.Override.OverriddenAt.UtcDateTime <= t)
            .OrderByDescending(r => r.Override.OverriddenAt)
            .Take(request.Limit)
            .Select(r => new HighAlertOverrideDto(
                r.Override.Id,
                r.Override.DispenseId,
                r.DispenseNumber ?? string.Empty,
                r.Override.MedicationConceptId,
                r.MedicationName ?? string.Empty,
                r.Override.PharmacyLocationId,
                r.LocationName ?? string.Empty,
                r.Override.MedicationClass,
                r.Override.Control,
                r.Override.ReasonItemId,
                r.ReasonName,
                r.Override.Comment,
                r.Override.OverriddenByUserId,
                r.UserName ?? string.Empty,
                r.Override.OverriddenAt))
            .ToList();

        return Result.Success<IReadOnlyList<HighAlertOverrideDto>>(filtered);
    }
}
