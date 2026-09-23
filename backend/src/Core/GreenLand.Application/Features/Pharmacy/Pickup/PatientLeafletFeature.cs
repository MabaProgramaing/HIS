using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Pickup;

// ---- DTOs ----------------------------------------------------------------------------------------

public sealed record PatientLeafletVersionDto(
    Guid Id,
    int Version,
    FormulaVersionStatus Status,
    Guid? PharmacyAttachmentId,
    string? AttachmentFileName,
    string? Summary,
    Guid? PublishedByUserId,
    string? PublishedByName,
    DateTimeOffset? PublishedAt,
    DateTimeOffset? RetiredAt);

public sealed record PatientLeafletDto(
    Guid Id,
    Guid? MedicationConceptId,
    string? MedicationName,
    Guid? TherapeuticClassItemId,
    string? TherapeuticClassName,
    CounselingLanguage Language,
    string Title,
    bool IsActive,
    IReadOnlyList<PatientLeafletVersionDto> Versions);

/// <summary>Why no leaflet could be selected. Each is a different thing to tell a pharmacist.</summary>
public enum LeafletSelectionOutcome
{
    /// <summary>A published leaflet was found.</summary>
    Selected = 1,

    /// <summary>This hospital has written no leaflet for this medicine or its class, in any language.</summary>
    NoLeafletAtAll = 2,

    /// <summary>A leaflet exists, but not in the language the counselling is being given in.</summary>
    NoLeafletInThatLanguage = 3,

    /// <summary>A leaflet exists in that language but no version of it is published yet.</summary>
    NoPublishedVersion = 4,
}

/// <summary>
/// What leaflet to hand over, or plainly why there is none (spec §31).
///
/// <para>
/// <b>A missing leaflet is visible, not silent.</b> The three failure outcomes are kept apart because
/// their remedies differ: nobody has written one, somebody must translate the one that exists, or
/// somebody must publish the draft that is already sitting there.
/// </para>
/// </summary>
public sealed record LeafletSelectionDto(
    LeafletSelectionOutcome Outcome,
    Guid? PatientLeafletId,
    Guid? PatientLeafletVersionId,
    int? Version,
    string? Title,
    Guid? PharmacyAttachmentId,
    CounselingLanguage? Language,
    bool IsClassLeaflet,
    string Message)
{
    public bool HasLeaflet => Outcome is LeafletSelectionOutcome.Selected;
}

// ---- Selection -----------------------------------------------------------------------------------

/// <summary>
/// Chooses the leaflet for a medication in a language (spec §31).
///
/// <para>
/// A static gate, the pattern this module already uses for its policy lookups. The ordering is the
/// repo's usual one: <b>a leaflet about the medicine beats a leaflet about its class</b>, and within
/// that, the newest published version wins.
/// </para>
/// </summary>
public static class PatientLeafletSelector
{
    public static async Task<LeafletSelectionDto> SelectAsync(
        IApplicationDbContext dbContext,
        Guid medicationConceptId,
        CounselingLanguage language,
        CancellationToken cancellationToken)
    {
        // An interpreted conversation has no written language of its own, so there is nothing to
        // select. Saying so beats handing over an English leaflet to somebody who does not read it.
        if (language is CounselingLanguage.Interpreted)
        {
            return None(
                LeafletSelectionOutcome.NoLeafletInThatLanguage,
                "The counselling was interpreted, so no written leaflet matches the language it was given in.");
        }

        var therapeuticClassId = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => c.Id == medicationConceptId)
            .Select(c => c.TherapeuticClassItemId)
            .FirstOrDefaultAsync(cancellationToken);

        var candidates = await dbContext.PatientLeaflets.AsNoTracking()
            .Where(l => l.IsActive)
            .Where(l => l.MedicationConceptId == medicationConceptId
                        || (therapeuticClassId != null && l.TherapeuticClassItemId == therapeuticClassId))
            .ToListAsync(cancellationToken);

        if (candidates.Count == 0)
        {
            return None(
                LeafletSelectionOutcome.NoLeafletAtAll,
                "No patient leaflet has been written for this medication or its therapeutic class.");
        }

        var inLanguage = candidates.Where(l => l.Language == language).ToList();

        if (inLanguage.Count == 0)
        {
            var languages = candidates.Select(l => l.Language.ToString()).Distinct().Order().ToList();

            return None(
                LeafletSelectionOutcome.NoLeafletInThatLanguage,
                $"A leaflet exists for this medication but not in {language}. Available: {string.Join(", ", languages)}.");
        }

        var leafletIds = inLanguage.Select(l => l.Id).ToList();

        var versions = await dbContext.PatientLeafletVersions.AsNoTracking()
            .Where(v => leafletIds.Contains(v.PatientLeafletId) && v.Status == FormulaVersionStatus.Published)
            .ToListAsync(cancellationToken);

        if (versions.Count == 0)
        {
            return None(
                LeafletSelectionOutcome.NoPublishedVersion,
                "A leaflet exists in this language but no version of it has been published.");
        }

        // The medicine's own leaflet beats its class's; within a leaflet, the newest published
        // version is the one in force.
        var chosen = inLanguage
            .Where(l => versions.Exists(v => v.PatientLeafletId == l.Id))
            .OrderByDescending(l => l.Specificity)
            .First();

        var version = versions
            .Where(v => v.PatientLeafletId == chosen.Id)
            .OrderByDescending(v => v.Version)
            .First();

        return new LeafletSelectionDto(
            LeafletSelectionOutcome.Selected,
            chosen.Id,
            version.Id,
            version.Version,
            chosen.Title,
            version.PharmacyAttachmentId,
            chosen.Language,
            chosen.MedicationConceptId is null,
            $"{chosen.Title} (v{version.Version}).");
    }

    private static LeafletSelectionDto None(LeafletSelectionOutcome outcome, string message) =>
        new(outcome, null, null, null, null, null, null, false, message);
}

public sealed record SelectPatientLeafletQuery(Guid MedicationConceptId, CounselingLanguage Language)
    : IQuery<Result<LeafletSelectionDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:counseling:read";
}

public sealed class SelectPatientLeafletQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<SelectPatientLeafletQuery, Result<LeafletSelectionDto>>
{
    public async Task<Result<LeafletSelectionDto>> Handle(
        SelectPatientLeafletQuery request, CancellationToken cancellationToken) =>
        Result.Success(await PatientLeafletSelector.SelectAsync(
            dbContext, request.MedicationConceptId, request.Language, cancellationToken));
}

/// <summary>
/// What leaflet a dispense's counselling should hand over, per medication on it (spec §31).
/// </summary>
public sealed record DispenseLeafletsQuery(Guid DispenseId, CounselingLanguage Language)
    : IQuery<Result<IReadOnlyList<DispenseLeafletDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:counseling:read";
}

public sealed record DispenseLeafletDto(Guid MedicationConceptId, string MedicationName, LeafletSelectionDto Selection);

public sealed class DispenseLeafletsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<DispenseLeafletsQuery, Result<IReadOnlyList<DispenseLeafletDto>>>
{
    public async Task<Result<IReadOnlyList<DispenseLeafletDto>>> Handle(
        DispenseLeafletsQuery request, CancellationToken cancellationToken)
    {
        var concepts = await dbContext.DispenseLines.AsNoTracking()
            .Where(l => l.DispenseId == request.DispenseId)
            .Join(dbContext.MedicationProducts.AsNoTracking(), l => l.MedicationProductId, p => p.Id,
                (_, p) => p.MedicationConceptId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (concepts.Count == 0)
            return Result.Success<IReadOnlyList<DispenseLeafletDto>>([]);

        var names = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => concepts.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.GenericNameEn, cancellationToken);

        var rows = new List<DispenseLeafletDto>();

        foreach (var conceptId in concepts)
        {
            var selection = await PatientLeafletSelector.SelectAsync(
                dbContext, conceptId, request.Language, cancellationToken);

            rows.Add(new DispenseLeafletDto(conceptId, names.GetValueOrDefault(conceptId) ?? string.Empty, selection));
        }

        return Result.Success<IReadOnlyList<DispenseLeafletDto>>(
            rows.OrderBy(r => r.MedicationName, StringComparer.OrdinalIgnoreCase).ToList());
    }
}

// ---- Governing the leaflets ----------------------------------------------------------------------

public sealed record SavePatientLeafletCommand(
    Guid? Id,
    CounselingLanguage Language,
    string Title,
    Guid? MedicationConceptId = null,
    Guid? TherapeuticClassItemId = null)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:counseling:govern";

    public string EntityName => "PatientLeaflet";

    public string? EntityId => Id?.ToString();
}

public sealed class SavePatientLeafletCommandValidator : AbstractValidator<SavePatientLeafletCommand>
{
    public SavePatientLeafletCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
    }
}

public sealed class SavePatientLeafletCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<SavePatientLeafletCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SavePatientLeafletCommand request, CancellationToken cancellationToken)
    {
        try
        {
            if (request.Id is { } id)
            {
                var existing = await dbContext.PatientLeaflets.FirstOrDefaultAsync(l => l.Id == id, cancellationToken);

                if (existing is null)
                    return Result.Failure<Guid>(Error.NotFound("PatientLeaflet.NotFound", "That leaflet no longer exists."));

                existing.Rename(request.Title);
                await unitOfWork.SaveChangesAsync(cancellationToken);

                return Result.Success(existing.Id);
            }

            // One leaflet per subject per language. Two would make "which leaflet" ambiguous at
            // exactly the moment a pharmacist is standing at the counter.
            var duplicate = await dbContext.PatientLeaflets.AsNoTracking()
                .AnyAsync(
                    l => l.Language == request.Language
                         && l.MedicationConceptId == request.MedicationConceptId
                         && l.TherapeuticClassItemId == request.TherapeuticClassItemId,
                    cancellationToken);

            if (duplicate)
            {
                return Result.Failure<Guid>(Error.Conflict(
                    "PatientLeaflet.Duplicate",
                    "A leaflet already covers this subject in this language. Draft a new version of it instead."));
            }

            var leaflet = PatientLeaflet.Create(
                request.Language, request.Title, request.MedicationConceptId, request.TherapeuticClassItemId);

            await unitOfWork.Repository<PatientLeaflet>().AddAsync(leaflet, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success(leaflet.Id);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PatientLeaflet.Invalid", ex.Message));
        }
    }
}

public sealed record SavePatientLeafletVersionCommand(
    Guid PatientLeafletId,
    Guid? VersionId,
    Guid? PharmacyAttachmentId = null,
    string? Summary = null)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:counseling:govern";

    public string EntityName => "PatientLeafletVersion";

    public string? EntityId => VersionId?.ToString();
}

public sealed class SavePatientLeafletVersionCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<SavePatientLeafletVersionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(
        SavePatientLeafletVersionCommand request, CancellationToken cancellationToken)
    {
        var leafletExists = await dbContext.PatientLeaflets.AsNoTracking()
            .AnyAsync(l => l.Id == request.PatientLeafletId, cancellationToken);

        if (!leafletExists)
            return Result.Failure<Guid>(Error.NotFound("PatientLeaflet.NotFound", "That leaflet no longer exists."));

        try
        {
            PatientLeafletVersion version;

            if (request.VersionId is { } versionId)
            {
                var existing = await dbContext.PatientLeafletVersions
                    .FirstOrDefaultAsync(v => v.Id == versionId, cancellationToken);

                if (existing is null)
                    return Result.Failure<Guid>(Error.NotFound("PatientLeafletVersion.NotFound", "That version no longer exists."));

                existing.UpdateDraft(request.Summary);
                version = existing;
            }
            else
            {
                var numbers = await dbContext.PatientLeafletVersions.AsNoTracking()
                    .Where(v => v.PatientLeafletId == request.PatientLeafletId)
                    .Select(v => v.Version)
                    .ToListAsync(cancellationToken);

                version = PatientLeafletVersion.CreateDraft(
                    request.PatientLeafletId, numbers.Count == 0 ? 1 : numbers.Max() + 1, request.Summary);

                await unitOfWork.Repository<PatientLeafletVersion>().AddAsync(version, cancellationToken);
            }

            if (request.PharmacyAttachmentId is { } attachmentId)
            {
                var attachment = await dbContext.PharmacyAttachments.AsNoTracking()
                    .Where(a => a.Id == attachmentId)
                    .Select(a => new { a.Classification })
                    .FirstOrDefaultAsync(cancellationToken);

                if (attachment is null)
                    return Result.Failure<Guid>(Error.NotFound("PharmacyAttachment.NotFound", "That document no longer exists."));

                if (attachment.Classification is not PharmacyAttachmentClassification.CounselingMaterial)
                {
                    return Result.Failure<Guid>(Error.Validation(
                        "PatientLeafletVersion.WrongClassification",
                        "A leaflet's document is counselling material. The classification decides who may see it."));
                }

                version.AttachDocument(attachmentId);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success(version.Id);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PatientLeafletVersion.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("PatientLeafletVersion.Immutable", ex.Message));
        }
    }
}

public sealed record PublishPatientLeafletVersionCommand(Guid Id)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:counseling:govern";

    public string EntityName => "PatientLeafletVersion";

    public string? EntityId => Id.ToString();
}

public sealed record RetirePatientLeafletVersionCommand(Guid Id)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:counseling:govern";

    public string EntityName => "PatientLeafletVersion";

    public string? EntityId => Id.ToString();
}

public sealed class PatientLeafletVersionLifecycleHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<PublishPatientLeafletVersionCommand, Result>,
        IRequestHandler<RetirePatientLeafletVersionCommand, Result>
{
    public async Task<Result> Handle(PublishPatientLeafletVersionCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var version = await dbContext.PatientLeafletVersions.FirstOrDefaultAsync(v => v.Id == request.Id, cancellationToken);

        if (version is null)
            return Result.Failure(Error.NotFound("PatientLeafletVersion.NotFound", "That version no longer exists."));

        try
        {
            version.Publish(userId, clock.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("PatientLeafletVersion.CannotPublish", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    public async Task<Result> Handle(RetirePatientLeafletVersionCommand request, CancellationToken cancellationToken)
    {
        var version = await dbContext.PatientLeafletVersions.FirstOrDefaultAsync(v => v.Id == request.Id, cancellationToken);

        if (version is null)
            return Result.Failure(Error.NotFound("PatientLeafletVersion.NotFound", "That version no longer exists."));

        try
        {
            version.Retire(clock.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("PatientLeafletVersion.CannotRetire", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Reading -------------------------------------------------------------------------------------

public sealed record PatientLeafletsQuery(
    Guid? MedicationConceptId = null, CounselingLanguage? Language = null, bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<PatientLeafletDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:counseling:read";
}

public sealed class PatientLeafletsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<PatientLeafletsQuery, Result<IReadOnlyList<PatientLeafletDto>>>
{
    public async Task<Result<IReadOnlyList<PatientLeafletDto>>> Handle(
        PatientLeafletsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PatientLeaflets.AsNoTracking().AsQueryable();

        if (!request.IncludeInactive)
            query = query.Where(l => l.IsActive);

        if (request.MedicationConceptId is { } conceptId)
            query = query.Where(l => l.MedicationConceptId == conceptId);

        if (request.Language is { } language)
            query = query.Where(l => l.Language == language);

        var leaflets = await query.ToListAsync(cancellationToken);

        if (leaflets.Count == 0)
            return Result.Success<IReadOnlyList<PatientLeafletDto>>([]);

        var leafletIds = leaflets.Select(l => l.Id).ToList();

        var versions = await dbContext.PatientLeafletVersions.AsNoTracking()
            .Where(v => leafletIds.Contains(v.PatientLeafletId))
            .ToListAsync(cancellationToken);

        var conceptIds = leaflets.Select(l => l.MedicationConceptId).OfType<Guid>().Distinct().ToList();

        var concepts = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => conceptIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.GenericNameEn, cancellationToken);

        var classIds = leaflets.Select(l => l.TherapeuticClassItemId).OfType<Guid>().Distinct().ToList();

        var classes = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .Where(i => classIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.NameEn, cancellationToken);

        var attachmentIds = versions.Select(v => v.PharmacyAttachmentId).OfType<Guid>().Distinct().ToList();

        var attachments = await dbContext.PharmacyAttachments.AsNoTracking()
            .Where(a => attachmentIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => a.FileName, cancellationToken);

        var userIds = versions.Select(v => v.PublishedByUserId).OfType<Guid>().Distinct().ToList();

        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Name.FullName, cancellationToken);

        var dtos = leaflets
            .OrderBy(l => l.Title, StringComparer.OrdinalIgnoreCase)
            .Select(leaflet => new PatientLeafletDto(
                leaflet.Id,
                leaflet.MedicationConceptId,
                leaflet.MedicationConceptId is { } id ? concepts.GetValueOrDefault(id) : null,
                leaflet.TherapeuticClassItemId,
                leaflet.TherapeuticClassItemId is { } classId ? classes.GetValueOrDefault(classId) : null,
                leaflet.Language,
                leaflet.Title,
                leaflet.IsActive,
                versions
                    .Where(v => v.PatientLeafletId == leaflet.Id)
                    .OrderByDescending(v => v.Version)
                    .Select(v => new PatientLeafletVersionDto(
                        v.Id,
                        v.Version,
                        v.Status,
                        v.PharmacyAttachmentId,
                        v.PharmacyAttachmentId is { } attachmentId ? attachments.GetValueOrDefault(attachmentId) : null,
                        v.Summary,
                        v.PublishedByUserId,
                        v.PublishedByUserId is { } publisher ? users.GetValueOrDefault(publisher) : null,
                        v.PublishedAt,
                        v.RetiredAt))
                    .ToList()))
            .ToList();

        return Result.Success<IReadOnlyList<PatientLeafletDto>>(dtos);
    }
}
