using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.PhysiotherapyAssessments;

public static class PhysiotherapyAssessmentPermissions
{
    public const string Read = "emr:physio-assessments:read";

    public const string Write = "emr:physio-assessments:write";
}

// --- DTOs -----------------------------------------------------------------------------------------

public sealed record PhysiotherapyAssessmentDto(
    Guid Id, Guid PatientId, Guid? EncounterId, string Kind, string Status, Guid? PreviousAssessmentId,
    PhysiotherapyAssessmentContent Content, DateTimeOffset AssessedAt, Guid AssessedBy, string? AssessedByName,
    DateTimeOffset? FinalizedAt, DateTimeOffset? EnteredInErrorAt, string? EnteredInErrorReason);

/// <summary>The fixed lists the assessment form measures against; the hospital's own lists are reference catalogs.</summary>
public sealed record PhysiotherapyReferenceDto(
    IReadOnlyList<RomMovement> RomMovements, IReadOnlyList<MmtMuscle> MmtMuscles, IReadOnlyList<PhysioReflex> Reflexes,
    IReadOnlyList<BodyRegion> BodyRegions);

// --- requests -------------------------------------------------------------------------------------

/// <summary>
/// Starts a draft for the patient: the first one is an initial assessment; once a final one exists, a
/// reassessment that starts from the latest final assessment's content. One draft at a time per patient.
/// </summary>
public sealed record StartPhysiotherapyAssessmentCommand(Guid PatientId, Guid? EncounterId = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => PhysiotherapyAssessmentPermissions.Write;
}

/// <summary>Saves a draft's content as the therapist goes; it may be incomplete, but never invalid.</summary>
public sealed record SavePhysiotherapyAssessmentCommand(Guid Id, PhysiotherapyAssessmentContent Content)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => PhysiotherapyAssessmentPermissions.Write;
}

/// <summary>Signs the draft off; from then on it is read-only and the next reassessment starts from it.</summary>
public sealed record FinalizePhysiotherapyAssessmentCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => PhysiotherapyAssessmentPermissions.Write;
}

public sealed record DiscardPhysiotherapyAssessmentDraftCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => PhysiotherapyAssessmentPermissions.Write;
}

public sealed record MarkPhysiotherapyAssessmentEnteredInErrorCommand(Guid Id, Guid ReasonItemId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => PhysiotherapyAssessmentPermissions.Write;
}

public sealed record ListPatientPhysiotherapyAssessmentsQuery(Guid PatientId)
    : IQuery<Result<IReadOnlyList<PhysiotherapyAssessmentDto>>>, IRequirePermission
{
    public string PermissionCode => PhysiotherapyAssessmentPermissions.Read;
}

public sealed record GetPhysiotherapyReferenceQuery : IQuery<Result<PhysiotherapyReferenceDto>>, IRequirePermission
{
    public string PermissionCode => PhysiotherapyAssessmentPermissions.Read;
}

// --- validators -----------------------------------------------------------------------------------

public sealed class StartPhysiotherapyAssessmentCommandValidator : AbstractValidator<StartPhysiotherapyAssessmentCommand>
{
    public StartPhysiotherapyAssessmentCommandValidator() => RuleFor(x => x.PatientId).NotEmpty();
}

public sealed class SavePhysiotherapyAssessmentCommandValidator : AbstractValidator<SavePhysiotherapyAssessmentCommand>
{
    public SavePhysiotherapyAssessmentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Content).NotNull();
    }
}

public sealed class FinalizePhysiotherapyAssessmentCommandValidator : AbstractValidator<FinalizePhysiotherapyAssessmentCommand>
{
    public FinalizePhysiotherapyAssessmentCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class DiscardPhysiotherapyAssessmentDraftCommandValidator : AbstractValidator<DiscardPhysiotherapyAssessmentDraftCommand>
{
    public DiscardPhysiotherapyAssessmentDraftCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class MarkPhysiotherapyAssessmentEnteredInErrorCommandValidator : AbstractValidator<MarkPhysiotherapyAssessmentEnteredInErrorCommand>
{
    public MarkPhysiotherapyAssessmentEnteredInErrorCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ReasonItemId).NotEmpty();
    }
}

// --- shared ---------------------------------------------------------------------------------------

public static class PhysiotherapyAssessmentDocument
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static string Serialize(PhysiotherapyAssessmentContent content) => JsonSerializer.Serialize(content, Options);

    public static PhysiotherapyAssessmentContent Deserialize(string json) =>
        JsonSerializer.Deserialize<PhysiotherapyAssessmentContent>(json, Options) ?? new PhysiotherapyAssessmentContent();

    /// <summary>
    /// Checks the content against the fixed rules and the reference catalogs (every coded value an active item of
    /// the catalog it belongs to), and a goal's care plan against the patient.
    /// </summary>
    public static async Task<Result> ValidateAsync(
        IApplicationDbContext dbContext, Guid patientId, PhysiotherapyAssessmentContent content, CancellationToken cancellationToken)
    {
        var problems = content.Problems();
        if (problems.Count > 0)
            return Result.Failure(Error.Validation("PhysiotherapyAssessment.Invalid", problems[0]));

        var references = content.CatalogReferences().Distinct().ToList();
        if (references.Count > 0)
        {
            var ids = references.Select(r => r.Id).Distinct().ToList();
            var found = await dbContext.ClinicalCatalogItems.AsNoTracking()
                .Where(i => ids.Contains(i.Id) && i.IsActive)
                .Join(dbContext.ClinicalCatalogs.AsNoTracking(), i => i.CatalogId, c => c.Id, (i, c) => new { i.Id, c.Code })
                .ToListAsync(cancellationToken);

            var missing = references.FirstOrDefault(r => !found.Any(f => f.Id == r.Id && f.Code == r.Catalog));
            if (missing != default)
                return Result.Failure(Error.Validation(
                    "ClinicalReference.InvalidItem", $"A selected value is not an active item of the '{missing.Catalog}' catalog."));
        }

        var carePlanIds = (content.Plan?.Goals ?? []).Where(g => g.CarePlanId is not null).Select(g => g.CarePlanId!.Value).Distinct().ToList();
        if (carePlanIds.Count > 0)
        {
            var theirs = await dbContext.CarePlans.AsNoTracking().CountAsync(c => carePlanIds.Contains(c.Id) && c.PatientId == patientId, cancellationToken);
            if (theirs != carePlanIds.Count)
                return Result.Failure(Error.Validation("PhysiotherapyAssessment.CarePlanNotThePatients", "A goal's care plan is not this patient's."));
        }

        return Result.Success();
    }

    internal static Error NotFound(Guid id) =>
        Error.NotFound("PhysiotherapyAssessment.NotFound", $"Physiotherapy assessment '{id}' was not found.");
}

// --- handlers -------------------------------------------------------------------------------------

public sealed class StartPhysiotherapyAssessmentCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<StartPhysiotherapyAssessmentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(StartPhysiotherapyAssessmentCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        if (!await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == request.PatientId, cancellationToken))
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        var assessments = await dbContext.PhysiotherapyAssessments.AsNoTracking()
            .Where(a => a.PatientId == request.PatientId && a.EnteredInErrorAt == null)
            .Select(a => new { a.Id, a.Status, a.FinalizedAt, a.ContentJson })
            .ToListAsync(cancellationToken);

        if (assessments.FirstOrDefault(a => a.Status == PhysiotherapyAssessmentStatus.Draft) is { } draft)
            return Result.Failure<Guid>(Error.Conflict(
                "PhysiotherapyAssessment.DraftOpen", $"This patient already has an assessment in progress ({draft.Id}). Finish or discard it first."));

        // Encounter: the one named (the patient's), else the visit in progress.
        Guid? encounterId = request.EncounterId;
        string? chiefComplaint;
        if (encounterId is { } named)
        {
            var visit = await dbContext.Encounters.AsNoTracking()
                .Where(e => e.Id == named && e.PatientId == request.PatientId)
                .Select(e => new { e.ChiefComplaint })
                .FirstOrDefaultAsync(cancellationToken);
            if (visit is null)
                return Result.Failure<Guid>(Error.Validation("PhysiotherapyAssessment.EncounterNotThePatients", "The visit is not this patient's."));
            chiefComplaint = visit.ChiefComplaint;
        }
        else
        {
            var open = (await dbContext.Encounters.AsNoTracking()
                    .Where(e => e.PatientId == request.PatientId && e.Status == EncounterStatus.InProgress)
                    .Select(e => new { e.Id, e.StartedAt, e.ChiefComplaint })
                    .ToListAsync(cancellationToken))
                .OrderByDescending(e => e.StartedAt)
                .FirstOrDefault();
            encounterId = open?.Id;
            chiefComplaint = open?.ChiefComplaint;
        }

        // A reassessment starts from the latest final assessment; an initial one from the visit's complaint.
        var previous = assessments
            .Where(a => a.Status == PhysiotherapyAssessmentStatus.Final)
            .OrderByDescending(a => a.FinalizedAt)
            .FirstOrDefault();

        var content = previous is not null
            ? PhysiotherapyAssessmentDocument.Deserialize(previous.ContentJson)
            : new PhysiotherapyAssessmentContent(Subjective: new PhysioSubjective(ChiefComplaint: chiefComplaint));

        var assessment = PhysiotherapyAssessment.Start(
            request.PatientId, encounterId, previous?.Id, PhysiotherapyAssessmentDocument.Serialize(content), userId, clock.UtcNow);

        await unitOfWork.Repository<PhysiotherapyAssessment>().AddAsync(assessment, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(assessment.Id);
    }
}

public sealed class SavePhysiotherapyAssessmentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SavePhysiotherapyAssessmentCommand, Result>
{
    public async Task<Result> Handle(SavePhysiotherapyAssessmentCommand request, CancellationToken cancellationToken)
    {
        var assessment = await dbContext.PhysiotherapyAssessments.FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);
        if (assessment is null)
            return Result.Failure(PhysiotherapyAssessmentDocument.NotFound(request.Id));

        if (assessment.Status != PhysiotherapyAssessmentStatus.Draft)
            return Result.Failure(Error.Conflict("PhysiotherapyAssessment.Final", "A final assessment cannot be changed. Start a reassessment instead."));

        var valid = await PhysiotherapyAssessmentDocument.ValidateAsync(dbContext, assessment.PatientId, request.Content, cancellationToken);
        if (valid.IsFailure)
            return valid;

        assessment.SaveDraft(PhysiotherapyAssessmentDocument.Serialize(request.Content));
        unitOfWork.Repository<PhysiotherapyAssessment>().Update(assessment);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class FinalizePhysiotherapyAssessmentCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<FinalizePhysiotherapyAssessmentCommand, Result>
{
    public async Task<Result> Handle(FinalizePhysiotherapyAssessmentCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var assessment = await dbContext.PhysiotherapyAssessments.FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);
        if (assessment is null)
            return Result.Failure(PhysiotherapyAssessmentDocument.NotFound(request.Id));

        if (assessment.Status != PhysiotherapyAssessmentStatus.Draft)
            return Result.Failure(Error.Conflict("PhysiotherapyAssessment.Final", "The assessment is already final."));

        // The least a signed assessment says: why the patient came, and where it hurts (or that it does not).
        var content = PhysiotherapyAssessmentDocument.Deserialize(assessment.ContentJson);
        if (string.IsNullOrWhiteSpace(content.Subjective?.ChiefComplaint))
            return Result.Failure(Error.Validation("PhysiotherapyAssessment.Incomplete", "Record the chief complaint before signing the assessment."));

        if (content.Pain is not { } pain || (!pain.NotApplicable && (pain.Sites?.Count ?? 0) == 0))
            return Result.Failure(Error.Validation(
                "PhysiotherapyAssessment.Incomplete", "Mark at least one pain site on the body chart, or mark pain not applicable."));

        assessment.Finalize(userId, clock.UtcNow);
        unitOfWork.Repository<PhysiotherapyAssessment>().Update(assessment);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class DiscardPhysiotherapyAssessmentDraftCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<DiscardPhysiotherapyAssessmentDraftCommand, Result>
{
    public async Task<Result> Handle(DiscardPhysiotherapyAssessmentDraftCommand request, CancellationToken cancellationToken)
    {
        var status = await dbContext.PhysiotherapyAssessments.AsNoTracking()
            .Where(a => a.Id == request.Id)
            .Select(a => (PhysiotherapyAssessmentStatus?)a.Status)
            .FirstOrDefaultAsync(cancellationToken);

        if (status is null)
            return Result.Failure(PhysiotherapyAssessmentDocument.NotFound(request.Id));

        if (status != PhysiotherapyAssessmentStatus.Draft)
            return Result.Failure(Error.Conflict("PhysiotherapyAssessment.Final", "A final assessment is not discarded; mark it entered in error."));

        await unitOfWork.Repository<PhysiotherapyAssessment>().SoftDeleteAsync(request.Id, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class MarkPhysiotherapyAssessmentEnteredInErrorCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<MarkPhysiotherapyAssessmentEnteredInErrorCommand, Result>
{
    public async Task<Result> Handle(MarkPhysiotherapyAssessmentEnteredInErrorCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var assessment = await dbContext.PhysiotherapyAssessments.FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);
        if (assessment is null)
            return Result.Failure(EnteredInError.NotFound("PhysiotherapyAssessment", request.Id));

        var reason = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(dbContext, request.ReasonItemId, EnteredInError.ReasonCatalog, cancellationToken);
        if (reason.IsFailure)
            return Result.Failure(reason.FirstError);

        try
        {
            assessment.MarkEnteredInError(userId, clock.UtcNow, request.ReasonItemId, reason.Value);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(EnteredInError.AlreadyWithdrawn(ex.Message));
        }

        unitOfWork.Repository<PhysiotherapyAssessment>().Update(assessment);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class ListPatientPhysiotherapyAssessmentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPatientPhysiotherapyAssessmentsQuery, Result<IReadOnlyList<PhysiotherapyAssessmentDto>>>
{
    public async Task<Result<IReadOnlyList<PhysiotherapyAssessmentDto>>> Handle(
        ListPatientPhysiotherapyAssessmentsQuery request, CancellationToken cancellationToken)
    {
        var assessments = await dbContext.PhysiotherapyAssessments.AsNoTracking()
            .Where(a => a.PatientId == request.PatientId)
            .ToListAsync(cancellationToken);

        var userIds = assessments.Select(a => a.AssessedBy).Distinct().ToList();
        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, u.Name.FirstName, u.Name.LastName })
            .ToDictionaryAsync(u => u.Id, u => $"{u.FirstName} {u.LastName}".Trim(), cancellationToken);

        return Result.Success<IReadOnlyList<PhysiotherapyAssessmentDto>>(
        [
            .. assessments
                .OrderByDescending(a => a.AssessedAt)
                .Select(a => new PhysiotherapyAssessmentDto(
                    a.Id, a.PatientId, a.EncounterId, a.Kind.ToString(), a.Status.ToString(), a.PreviousAssessmentId,
                    PhysiotherapyAssessmentDocument.Deserialize(a.ContentJson), a.AssessedAt, a.AssessedBy, users.GetValueOrDefault(a.AssessedBy),
                    a.FinalizedAt, a.EnteredInErrorAt, a.EnteredInErrorReason)),
        ]);
    }
}

public sealed class GetPhysiotherapyReferenceQueryHandler
    : IRequestHandler<GetPhysiotherapyReferenceQuery, Result<PhysiotherapyReferenceDto>>
{
    public Task<Result<PhysiotherapyReferenceDto>> Handle(GetPhysiotherapyReferenceQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success(new PhysiotherapyReferenceDto(
            PhysiotherapyReference.RomMovements, PhysiotherapyReference.MmtMuscles, PhysiotherapyReference.Reflexes, PhysiotherapyReference.BodyRegions)));
}

public sealed class PhysiotherapyAssessmentFinalizedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : INotificationHandler<DomainEventNotification<PhysiotherapyAssessmentFinalizedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<PhysiotherapyAssessmentFinalizedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;
        var reassessment = domainEvent.Kind == PhysiotherapyAssessmentKind.Reassessment;

        dbContext.ClinicalTimelineEvents.Add(ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.PhysiotherapyAssessmentFinalized,
            clock.UtcNow,
            new TimelineSummary(
                reassessment ? "physioReassessmentFinalized" : "physioAssessmentFinalized",
                reassessment ? "Physiotherapy reassessment signed" : "Physiotherapy assessment signed"),
            nameof(PhysiotherapyAssessment),
            domainEvent.AssessmentId,
            domainEvent.EncounterId));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
