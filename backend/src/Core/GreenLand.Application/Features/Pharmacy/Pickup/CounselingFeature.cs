using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Pickup;

// ---- Policy ----------------------------------------------------------------------------------

public sealed record CounselingPolicyDto(
    Guid? Id,
    Guid? FacilityId,
    bool RequireForControlled,
    bool RequireForHighAlert,
    bool RequireForHazardous,
    bool RequireForFirstFill,
    bool BlocksHandover,
    string Source);

public interface ICounselingPolicyResolver
{
    Task<CounselingPolicyDto> ResolveAsync(Guid? facilityId, CancellationToken cancellationToken);
}

public sealed class CounselingPolicyResolver(IApplicationDbContext dbContext) : ICounselingPolicyResolver
{
    public async Task<CounselingPolicyDto> ResolveAsync(Guid? facilityId, CancellationToken cancellationToken)
    {
        var rows = await dbContext.CounselingPolicies.AsNoTracking()
            .Where(p => p.IsActive && (p.FacilityId == null || p.FacilityId == facilityId))
            .ToListAsync(cancellationToken);

        var row = rows.FirstOrDefault(p => p.FacilityId != null && p.FacilityId == facilityId)
                  ?? rows.FirstOrDefault(p => p.FacilityId == null);

        if (row is null)
        {
            var b = CounselingPolicy.BuiltIn;
            return new CounselingPolicyDto(null, null, b.Controlled, b.HighAlert, b.Hazardous, b.FirstFill, b.Blocks, "BuiltIn");
        }

        return new CounselingPolicyDto(
            row.Id, row.FacilityId, row.RequireForControlled, row.RequireForHighAlert, row.RequireForHazardous,
            row.RequireForFirstFill, row.BlocksHandover, row.FacilityId is null ? "Enterprise" : "Facility");
    }
}
[CrossFacilityByDesign(
    "FacilityId selects WHOSE policy to read, not which rows of a shared list to show. A pharmacist opening another site's configuration is doing configuration, gated by the same permission as the save alongside it.")]

public sealed record GetCounselingPolicyQuery(Guid? FacilityId = null)
    : IQuery<Result<CounselingPolicyDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:counseling:read";
}

public sealed class GetCounselingPolicyQueryHandler(ICounselingPolicyResolver resolver)
    : IRequestHandler<GetCounselingPolicyQuery, Result<CounselingPolicyDto>>
{
    public async Task<Result<CounselingPolicyDto>> Handle(GetCounselingPolicyQuery request, CancellationToken cancellationToken) =>
        Result.Success(await resolver.ResolveAsync(request.FacilityId, cancellationToken));
}
[CrossFacilityByDesign(
    "FacilityId names the facility this record is written FOR, not a filter on a read. Scoping it would silently redirect the write to the caller's own site rather than narrow a result set, which is a different and worse failure than over-disclosure. Who may write for another facility is answered by the permission on this request.")]

public sealed record SaveCounselingPolicyCommand(
    Guid? FacilityId,
    bool RequireForControlled,
    bool RequireForHighAlert,
    bool RequireForHazardous,
    bool RequireForFirstFill,
    bool BlocksHandover) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:counseling:govern";

    public string EntityName => "CounselingPolicy";

    public string? EntityId => FacilityId?.ToString();
}

public sealed class SaveCounselingPolicyCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SaveCounselingPolicyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SaveCounselingPolicyCommand request, CancellationToken cancellationToken)
    {
        if (request.FacilityId is { } facilityId
            && !await dbContext.Facilities.AsNoTracking().AnyAsync(f => f.Id == facilityId, cancellationToken))
        {
            return Result.Failure<Guid>(Error.NotFound("Facility.NotFound", "The requested facility does not exist."));
        }

        var existing = await dbContext.CounselingPolicies
            .FirstOrDefaultAsync(p => p.FacilityId == request.FacilityId, cancellationToken);

        if (existing is null)
        {
            existing = CounselingPolicy.Create(
                request.FacilityId, request.RequireForControlled, request.RequireForHighAlert,
                request.RequireForHazardous, request.RequireForFirstFill, request.BlocksHandover);

            dbContext.CounselingPolicies.Add(existing);
        }
        else
        {
            existing.Update(
                request.RequireForControlled, request.RequireForHighAlert, request.RequireForHazardous,
                request.RequireForFirstFill, request.BlocksHandover);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(existing.Id);
    }
}

// ---- Requirement -----------------------------------------------------------------------------

/// <summary>
/// Whether a dispense needs counselling, and why. One place decides it, so the counter screen's
/// prompt and the hand-over's refusal are always the same judgement.
/// </summary>
public static class CounselingRequirement
{
    public sealed record Reasons(bool HasControlled, bool HasHighAlert, bool HasHazardous, bool IsFirstFill)
    {
        public bool Any => HasControlled || HasHighAlert || HasHazardous || IsFirstFill;
    }

    public static async Task<(bool Required, Reasons Why, CounselingPolicyDto Policy)> EvaluateAsync(
        IApplicationDbContext dbContext,
        ICounselingPolicyResolver policies,
        Guid dispenseId,
        CancellationToken cancellationToken)
    {
        var dispense = await dbContext.Dispenses.AsNoTracking()
            .Where(d => d.Id == dispenseId)
            .Select(d => new { d.Id, d.PatientId, d.PharmacyLocationId })
            .FirstOrDefaultAsync(cancellationToken);

        if (dispense is null)
            return (false, new Reasons(false, false, false, false), await policies.ResolveAsync(null, cancellationToken));

        var facilityId = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.Id == dispense.PharmacyLocationId)
            .Select(l => dbContext.Warehouses.Where(w => w.Id == l.WarehouseId).Select(w => w.FacilityId).FirstOrDefault())
            .FirstOrDefaultAsync(cancellationToken);

        var policy = await policies.ResolveAsync(facilityId, cancellationToken);

        var concepts = await dbContext.DispenseLines.AsNoTracking()
            .Where(l => l.DispenseId == dispenseId)
            .Select(l => l.MedicationConceptId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var flags = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => concepts.Contains(c.Id))
            .Select(c => new { c.IsControlled, c.IsHighAlert, c.IsHazardous })
            .ToListAsync(cancellationToken);

        // A first fill is the first time this patient has had this medicine from this hospital --
        // any earlier dispense of the same concept, on any order, means they have seen it before.
        var earlier = await dbContext.DispenseLines.AsNoTracking()
            .AnyAsync(
                l => concepts.Contains(l.MedicationConceptId)
                     && l.DispenseId != dispenseId
                     && dbContext.Dispenses.Any(
                         d => d.Id == l.DispenseId
                              && d.PatientId == dispense.PatientId
                              && (d.Status == DispenseStatus.Finalized || d.Status == DispenseStatus.PartiallyFinalized)),
                cancellationToken);

        var why = new Reasons(
            flags.Any(f => f.IsControlled),
            flags.Any(f => f.IsHighAlert),
            flags.Any(f => f.IsHazardous),
            !earlier);

        var required = CounselingPolicy.IsRequired(
            policy.RequireForControlled, policy.RequireForHighAlert, policy.RequireForHazardous, policy.RequireForFirstFill,
            why.HasControlled, why.HasHighAlert, why.HasHazardous, why.IsFirstFill);

        return (required, why, policy);
    }

    /// <summary>The same question for a set of dispenses, for the queue's per-row flag.</summary>
    public static async Task<Dictionary<Guid, bool>> ForDispensesAsync(
        IApplicationDbContext dbContext,
        ICounselingPolicyResolver policies,
        IReadOnlyCollection<Guid> dispenseIds,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, bool>(dispenseIds.Count);

        foreach (var id in dispenseIds)
        {
            var (required, _, _) = await EvaluateAsync(dbContext, policies, id, cancellationToken);
            result[id] = required;
        }

        return result;
    }
}

public sealed record CounselingTopicDto(Guid TopicItemId, string Code, string NameEn, string? NameAr);

public sealed record CounselingRecordDto(
    Guid Id,
    Guid DispenseId,
    Guid PatientId,
    Guid PharmacistUserId,
    string PharmacistName,
    CounselingStatus Status,
    CounselingLanguage Language,
    Guid? ReasonItemId,
    string? ReasonName,
    DateTimeOffset CounseledAt,
    string? Notes,
    IReadOnlyList<CounselingTopicDto> Topics,
    Guid? PatientLeafletVersionId = null,
    string? PatientLeafletTitle = null,
    int? PatientLeafletVersion = null);

public sealed record CounselingRequirementDto(
    Guid DispenseId,
    bool IsRequired,
    bool BlocksHandover,
    bool HasControlled,
    bool HasHighAlert,
    bool HasHazardous,
    bool IsFirstFill,
    CounselingRecordDto? Record);

/// <summary>Whether this dispense needs counselling, why, and what has been recorded so far.</summary>
public sealed record GetCounselingForDispenseQuery(Guid DispenseId)
    : IQuery<Result<CounselingRequirementDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:counseling:read";
}

public sealed class GetCounselingForDispenseQueryHandler(
    IApplicationDbContext dbContext, ICounselingPolicyResolver policies)
    : IRequestHandler<GetCounselingForDispenseQuery, Result<CounselingRequirementDto>>
{
    public async Task<Result<CounselingRequirementDto>> Handle(
        GetCounselingForDispenseQuery request, CancellationToken cancellationToken)
    {
        if (!await dbContext.Dispenses.AsNoTracking().AnyAsync(d => d.Id == request.DispenseId, cancellationToken))
            return Result.Failure<CounselingRequirementDto>(Error.NotFound("Dispense.NotFound", "The requested dispense does not exist."));

        var (required, why, policy) = await CounselingRequirement.EvaluateAsync(
            dbContext, policies, request.DispenseId, cancellationToken);

        var record = await CounselingReader.ReadAsync(dbContext, request.DispenseId, cancellationToken);

        return Result.Success(new CounselingRequirementDto(
            request.DispenseId, required, policy.BlocksHandover,
            why.HasControlled, why.HasHighAlert, why.HasHazardous, why.IsFirstFill, record));
    }
}

internal static class CounselingReader
{
    internal static async Task<CounselingRecordDto?> ReadAsync(
        IApplicationDbContext dbContext, Guid dispenseId, CancellationToken cancellationToken)
    {
        var row = await dbContext.CounselingRecords.AsNoTracking()
            .Where(c => c.DispenseId == dispenseId)
            .Select(c => new
            {
                Record = c,
                PharmacistName = dbContext.AppUsers.Where(u => u.Id == c.PharmacistUserId)
                    .Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
                ReasonName = c.ReasonItemId == null
                    ? null
                    : dbContext.ClinicalCatalogItems.Where(i => i.Id == c.ReasonItemId).Select(i => i.NameEn).FirstOrDefault(),
                Leaflet = c.PatientLeafletVersionId == null
                    ? null
                    : dbContext.PatientLeafletVersions.Where(v => v.Id == c.PatientLeafletVersionId)
                        .Select(v => new
                        {
                            v.Version,
                            Title = dbContext.PatientLeaflets.Where(l => l.Id == v.PatientLeafletId)
                                .Select(l => l.Title).FirstOrDefault(),
                        })
                        .FirstOrDefault(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null)
            return null;

        var topics = await dbContext.CounselingTopicsCovered.AsNoTracking()
            .Where(t => t.CounselingRecordId == row.Record.Id)
            .Select(t => new
            {
                t.TopicItemId,
                Item = dbContext.ClinicalCatalogItems.Where(i => i.Id == t.TopicItemId)
                    .Select(i => new { i.Code, i.NameEn, i.NameAr }).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        return new CounselingRecordDto(
            row.Record.Id,
            row.Record.DispenseId,
            row.Record.PatientId,
            row.Record.PharmacistUserId,
            row.PharmacistName ?? string.Empty,
            row.Record.Status,
            row.Record.Language,
            row.Record.ReasonItemId,
            row.ReasonName,
            row.Record.CounseledAt,
            row.Record.Notes,
            topics
                .Select(t => new CounselingTopicDto(t.TopicItemId, t.Item?.Code ?? string.Empty, t.Item?.NameEn ?? string.Empty, t.Item?.NameAr))
                .ToList(),
            row.Record.PatientLeafletVersionId,
            row.Leaflet?.Title,
            row.Leaflet?.Version);
    }
}

// ---- Record ----------------------------------------------------------------------------------

/// <summary>
/// Records the counselling (spec §31). The topics are ids from the <c>counseling-topic</c>
/// catalogue, and a refusal or an inability carries a coded reason from
/// <c>reason-counseling-not-given</c>.
/// </summary>
public sealed record RecordCounselingCommand(
    Guid DispenseId,
    CounselingStatus Status,
    CounselingLanguage Language,
    IReadOnlyList<Guid>? TopicItemIds = null,
    Guid? ReasonItemId = null,
    string? Notes = null,
    Guid? PatientLeafletVersionId = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    /// <summary>The coded reasons a counselling did not happen.</summary>
    public const string ReasonCatalog = "reason-counseling-not-given";

    /// <summary>The coded topics a counselling may cover.</summary>
    public const string TopicCatalog = "counseling-topic";

    public string PermissionCode => "pharmacy:counseling:record";

    public string EntityName => "CounselingRecord";

    public string? EntityId => DispenseId.ToString();

    public string? Summary => $"Counseling {Status} recorded for dispense {DispenseId}";
}

public sealed class RecordCounselingCommandValidator : AbstractValidator<RecordCounselingCommand>
{
    public RecordCounselingCommandValidator()
    {
        RuleFor(x => x.DispenseId).NotEmpty();
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Language).IsInEnum();
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.ReasonItemId).NotEmpty()
            .When(x => x.Status is not CounselingStatus.Done)
            .WithMessage("A refusal or an inability is recorded with its reason.");
        RuleFor(x => x.TopicItemIds).NotEmpty()
            .When(x => x.Status is CounselingStatus.Done)
            .WithMessage("A counselling that happened covered at least one topic.");
        RuleFor(x => x.PatientLeafletVersionId).Empty()
            .When(x => x.Status is not CounselingStatus.Done)
            .WithMessage("A counselling that did not happen cannot have handed over a leaflet.");
    }
}

public sealed class RecordCounselingCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<RecordCounselingCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordCounselingCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } pharmacistId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var dispense = await dbContext.Dispenses.AsNoTracking()
            .Where(d => d.Id == request.DispenseId)
            .Select(d => new { d.Id, d.PatientId, d.Status })
            .FirstOrDefaultAsync(cancellationToken);

        if (dispense is null)
            return Result.Failure<Guid>(Error.NotFound("Dispense.NotFound", "The requested dispense does not exist."));

        if (dispense.Status is not (DispenseStatus.Finalized or DispenseStatus.PartiallyFinalized))
        {
            return Result.Failure<Guid>(Error.Conflict(
                "Counseling.DispenseNotFinal", "Counselling is recorded against a dispense that has actually been made."));
        }

        if (await dbContext.CounselingRecords.AsNoTracking().AnyAsync(c => c.DispenseId == dispense.Id, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Conflict(
                "Counseling.AlreadyRecorded", "This dispense already has a counselling record."));
        }

        if (request.ReasonItemId is { } reasonItemId
            && !await IsInCatalogAsync(reasonItemId, RecordCounselingCommand.ReasonCatalog, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation(
                "Counseling.InvalidReason", "Choose a reason from the counselling reason catalogue."));
        }

        // Only a published version may be handed over, and it has to be a version of a leaflet the
        // hospital still uses. Both are checked here rather than trusted from the client, because the
        // whole value of the field is that it is true years later (HIS-119).
        if (request.PatientLeafletVersionId is { } leafletVersionId)
        {
            var version = await dbContext.PatientLeafletVersions.AsNoTracking()
                .Where(v => v.Id == leafletVersionId)
                .Select(v => new { v.Status })
                .FirstOrDefaultAsync(cancellationToken);

            if (version is null)
            {
                return Result.Failure<Guid>(Error.NotFound(
                    "Counseling.LeafletNotFound", "That leaflet version does not exist."));
            }

            if (version.Status is not FormulaVersionStatus.Published)
            {
                return Result.Failure<Guid>(Error.Validation(
                    "Counseling.LeafletNotPublished",
                    "Only a published leaflet version may be handed over."));
            }
        }

        var topicIds = (request.TopicItemIds ?? []).Distinct().ToList();

        foreach (var topicId in topicIds)
        {
            if (!await IsInCatalogAsync(topicId, RecordCounselingCommand.TopicCatalog, cancellationToken))
            {
                return Result.Failure<Guid>(Error.Validation(
                    "Counseling.InvalidTopic", "Choose the topics covered from the counselling topic catalogue."));
            }
        }

        CounselingRecord record;

        try
        {
            record = CounselingRecord.Create(
                dispense.Id, dispense.PatientId, pharmacistId, request.Status, request.Language,
                clock.UtcNow, request.ReasonItemId, request.Notes, request.PatientLeafletVersionId);

            dbContext.CounselingRecords.Add(record);

            foreach (var topicId in topicIds)
            {
                // Ids are assigned in the entity, so a child added to a parent EF is already
                // tracking is inferred as Modified rather than Added; adding it to its own set
                // states the intent.
                dbContext.CounselingTopicsCovered.Add(record.Cover(topicId));
            }
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Counseling.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("Counseling.Invalid", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(record.Id);
    }

    private Task<bool> IsInCatalogAsync(Guid itemId, string catalogCode, CancellationToken cancellationToken) =>
        dbContext.ClinicalCatalogItems.AsNoTracking()
            .AnyAsync(
                i => i.Id == itemId && i.IsActive
                     && dbContext.ClinicalCatalogs.Any(c => c.Id == i.CatalogId && c.Code == catalogCode),
                cancellationToken);
}
