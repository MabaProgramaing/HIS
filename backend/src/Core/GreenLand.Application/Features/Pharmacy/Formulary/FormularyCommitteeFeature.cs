using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Formulary;

// ---- DTOs ----------------------------------------------------------------------------------------

public sealed record FormularyAgendaItemDto(
    Guid Id,
    Guid CommitteeMeetingId,
    Guid PharmacyAuthorizationRequestId,
    string Title,
    int DisplayOrder,
    CommitteeAgendaItemStatus Status,
    Guid? CommitteeDecisionId,
    string? Notes,
    Guid? MedicationConceptId,
    string? MedicationName,
    PharmacyAuthorizationKind RequestKind,
    PharmacyAuthorizationStatus RequestStatus,
    FormularyStatus? RequestedFormularyStatus,
    string? RationaleNote,
    string? DecisionSummary,
    CommitteeDecisionOutcome? DecisionOutcome,
    DateTimeOffset? DecidedAt);

public sealed record FormularyCommitteeMeetingDto(
    Guid Id,
    Guid CommitteeId,
    string CommitteeName,
    DateTimeOffset ScheduledAt,
    CommitteeMeetingStatus Status,
    int QuorumRequired,
    int AgendaItemCount,
    int OpenAgendaItemCount,
    bool HasMinutes,
    IReadOnlyList<FormularyAgendaItemDto> Agenda);

// ---- Building the agenda -------------------------------------------------------------------------

/// <summary>
/// Tables every open formulary request on a meeting's agenda (spec §6).
///
/// <para>
/// The agenda is built from the requests rather than typed, because a request that never reached an
/// agenda is the failure this exists to prevent: HIS-085 routes a request, and before this nobody
/// ran the committee it was routed to.
/// </para>
/// </summary>
public sealed record BuildFormularyAgendaCommand(Guid CommitteeMeetingId)
    : ICommand<Result<int>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:formulary:govern";

    public string EntityName => "CommitteeMeeting";

    public string? EntityId => CommitteeMeetingId.ToString();
}

public sealed class BuildFormularyAgendaCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<BuildFormularyAgendaCommand, Result<int>>
{
    public async Task<Result<int>> Handle(BuildFormularyAgendaCommand request, CancellationToken cancellationToken)
    {
        var meeting = await dbContext.CommitteeMeetings.AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == request.CommitteeMeetingId, cancellationToken);

        if (meeting is null)
            return Result.Failure<int>(Error.NotFound("CommitteeMeeting.NotFound", "That meeting no longer exists."));

        if (meeting.Status is not CommitteeMeetingStatus.Scheduled)
        {
            return Result.Failure<int>(Error.Conflict(
                "CommitteeMeeting.NotScheduled",
                $"A '{meeting.Status}' meeting's agenda can no longer be built."));
        }

        // A formulary change is the committee's business. A non-formulary request for one patient is
        // not: it is a clinical authorization that HIS-085 already routes, and tabling it would put a
        // single patient's prescription in front of a governance committee.
        var open = await dbContext.PharmacyAuthorizationRequests.AsNoTracking()
            .Where(r => r.Kind == PharmacyAuthorizationKind.FormularyChange)
            .Where(r => r.Status == PharmacyAuthorizationStatus.Submitted
                        || r.Status == PharmacyAuthorizationStatus.PendingExternalApproval)
            .Select(r => new
            {
                r.Id,
                r.MedicationConceptId,
                r.RequestedFormularyStatus,
                r.RequestedAt,
                MedicationName = dbContext.MedicationConcepts
                    .Where(c => c.Id == r.MedicationConceptId).Select(c => c.GenericNameEn).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        if (open.Count == 0)
            return Result.Success(0);

        var alreadyTabled = await dbContext.CommitteeAgendaItems.AsNoTracking()
            .Where(i => i.CommitteeMeetingId == meeting.Id && i.CaseReferenceType == FormularyCommittee.CaseReferenceType)
            .Select(i => i.CaseReferenceId)
            .ToListAsync(cancellationToken);

        var tabled = alreadyTabled.ToHashSet();

        // Ordered by when they were asked, so the oldest request is not perpetually last.
        var toTable = open
            .Where(r => !tabled.Contains(r.Id))
            .OrderBy(r => r.RequestedAt)
            .ToList();

        var nextOrder = alreadyTabled.Count;

        foreach (var item in toTable)
        {
            dbContext.CommitteeAgendaItems.Add(CommitteeAgendaItem.Table(
                meeting.Id,
                FormularyCommittee.CaseReferenceType,
                item.Id,
                $"{item.MedicationName ?? "Unnamed medication"} — {item.RequestedFormularyStatus?.ToString() ?? "formulary change"}",
                nextOrder++));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(toTable.Count);
    }
}

// ---- Deciding an item ----------------------------------------------------------------------------

/// <summary>
/// Records what the committee decided about one agenda item, and <b>writes the formulary entry</b>
/// (spec §6).
///
/// <para>
/// The two halves are one act on purpose. A committee decision that did not change the formulary
/// would be minutes nobody acted on, and a formulary entry with no decision behind it is exactly
/// what §6's governance requirement exists to stop. They are written in one unit of work, so a
/// formulary status in force always has a meeting behind it.
/// </para>
/// </summary>
public sealed record RecordFormularyCommitteeDecisionCommand(
    Guid CommitteeAgendaItemId,
    CommitteeDecisionOutcome Outcome,
    string DecisionSummary,
    FormularyStatus? Status = null,
    DateOnly? EffectiveFrom = null,
    bool RequiresApproval = false,
    DateOnly? ReviewDate = null,
    string? RationaleNotes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:formulary:govern";

    public string EntityName => "CommitteeDecision";

    public string? EntityId => CommitteeAgendaItemId.ToString();
}

public sealed class RecordFormularyCommitteeDecisionCommandValidator
    : AbstractValidator<RecordFormularyCommitteeDecisionCommand>
{
    public RecordFormularyCommitteeDecisionCommandValidator()
    {
        RuleFor(x => x.CommitteeAgendaItemId).NotEmpty();
        RuleFor(x => x.DecisionSummary).NotEmpty().MaximumLength(4000);
        RuleFor(x => x.RationaleNotes).MaximumLength(2000);

        // An approval that does not say what the formulary now says, and from when, is not a
        // decision anybody can act on.
        RuleFor(x => x.Status).NotNull()
            .When(x => x.Outcome is CommitteeDecisionOutcome.Approved or CommitteeDecisionOutcome.ConditionallyApproved)
            .WithMessage("An approved formulary decision has to say what the status becomes.");

        RuleFor(x => x.EffectiveFrom).NotNull()
            .When(x => x.Outcome is CommitteeDecisionOutcome.Approved or CommitteeDecisionOutcome.ConditionallyApproved)
            .WithMessage("An approved formulary decision has to say when it takes effect.");
    }
}

public sealed class RecordFormularyCommitteeDecisionCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<RecordFormularyCommitteeDecisionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(
        RecordFormularyCommitteeDecisionCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var item = await dbContext.CommitteeAgendaItems
            .FirstOrDefaultAsync(i => i.Id == request.CommitteeAgendaItemId, cancellationToken);

        if (item is null)
            return Result.Failure<Guid>(Error.NotFound("CommitteeAgendaItem.NotFound", "That agenda item no longer exists."));

        if (item.CaseReferenceType != FormularyCommittee.CaseReferenceType)
        {
            return Result.Failure<Guid>(Error.Validation(
                "CommitteeAgendaItem.NotAFormularyItem",
                "That agenda item is not a formulary request. Another module owns it."));
        }

        // The shared model attributes a committee decision to an employee, not to a user account:
        // a governance decision is made by a named member of staff. A pharmacist who is not linked
        // to an employee record is told so rather than having the decision recorded anonymously.
        var employeeId = await dbContext.Employees.AsNoTracking()
            .Where(e => e.AppUserId == userId)
            .Select(e => (Guid?)e.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (employeeId is not { } recordedBy)
        {
            return Result.Failure<Guid>(Error.Validation(
                "CommitteeDecision.NoEmployeeRecord",
                "A committee decision is attributed to a member of staff. This account is not linked to an employee record."));
        }

        var authorizationRequest = await dbContext.PharmacyAuthorizationRequests
            .FirstOrDefaultAsync(r => r.Id == item.CaseReferenceId, cancellationToken);

        if (authorizationRequest is null)
            return Result.Failure<Guid>(Error.NotFound("PharmacyAuthorizationRequest.NotFound", "The request behind this item no longer exists."));

        var now = clock.UtcNow;

        var decision = CommitteeDecision.Create(
            item.CommitteeMeetingId,
            item.CaseReferenceType,
            item.CaseReferenceId,
            request.DecisionSummary,
            request.Outcome,
            now,
            recordedBy);

        dbContext.CommitteeDecisions.Add(decision);

        try
        {
            item.RecordDecision(decision.Id);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("CommitteeAgendaItem.AlreadyDecided", ex.Message));
        }

        // Deferring is a real outcome, not a failure to decide. The request stays open and the item
        // can be tabled again at the next meeting.
        if (request.Outcome is CommitteeDecisionOutcome.Deferred)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success(decision.Id);
        }

        if (request.Outcome is CommitteeDecisionOutcome.Rejected)
        {
            authorizationRequest.Reject(now, userId, request.DecisionSummary);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success(decision.Id);
        }

        // Approved, or approved with conditions: the formulary itself changes.
        if (authorizationRequest.MedicationConceptId is not { } conceptId)
        {
            return Result.Failure<Guid>(Error.Validation(
                "PharmacyAuthorizationRequest.NoMedication",
                "This request names no medication, so there is no formulary entry to write."));
        }

        var write = await WriteFormularyEntryAsync(
            dbContext, conceptId, request, userId, DateOnly.FromDateTime(now.UtcDateTime), decision.Id, cancellationToken);

        if (write.IsFailure)
            return Result.Failure<Guid>(write.FirstError);

        authorizationRequest.Approve(now, userId, request.DecisionSummary);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(decision.Id);
    }

    /// <summary>
    /// Supersedes the medication's current entry, or creates the first one.
    ///
    /// <para>
    /// <see cref="FormularyEntry.SupersedeWith"/> closes the old entry the day before the new one
    /// takes effect and returns the next version — effective dating the repo already built, so a
    /// prior order keeps the status that was in force when it was placed.
    /// </para>
    /// </summary>
    private static async Task<Result> WriteFormularyEntryAsync(
        IApplicationDbContext dbContext,
        Guid medicationConceptId,
        RecordFormularyCommitteeDecisionCommand request,
        Guid decidedByUserId,
        DateOnly decidedOn,
        Guid decisionId,
        CancellationToken cancellationToken)
    {
        var status = request.Status!.Value;
        var effectiveFrom = request.EffectiveFrom!.Value;
        var reference = decisionId.ToString();

        var existing = await dbContext.FormularyEntries
            .Where(e => e.MedicationConceptId == medicationConceptId)
            .ToListAsync(cancellationToken);

        var current = existing.OrderByDescending(e => e.Version).FirstOrDefault();

        if (current is null)
        {
            dbContext.FormularyEntries.Add(FormularyEntry.Create(
                medicationConceptId, status, effectiveFrom, request.RequiresApproval,
                reviewDate: request.ReviewDate,
                decisionReference: reference,
                rationaleNotes: request.RationaleNotes,
                decidedByUserId: decidedByUserId,
                decidedOn: decidedOn));

            return Result.Success();
        }

        try
        {
            var next = current.SupersedeWith(
                status, effectiveFrom, request.RequiresApproval, request.ReviewDate,
                reference, request.RationaleNotes, decidedByUserId, decidedOn);

            // Stated outright: the superseding entry is a brand-new row hung off nothing, and the
            // current one is tracked from a query (HIS-104, docs/backend/Shared/ef-tracking.md).
            dbContext.FormularyEntries.Add(next);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("FormularyEntry.EffectiveDateNotAfter", ex.Message));
        }

        return Result.Success();
    }
}

// ---- Deferring and withdrawing -------------------------------------------------------------------

public sealed record SetFormularyAgendaItemStatusCommand(
    Guid CommitteeAgendaItemId, bool Withdraw, string? Notes = null)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:formulary:govern";

    public string EntityName => "CommitteeAgendaItem";

    public string? EntityId => CommitteeAgendaItemId.ToString();
}

public sealed class SetFormularyAgendaItemStatusCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<SetFormularyAgendaItemStatusCommand, Result>
{
    public async Task<Result> Handle(SetFormularyAgendaItemStatusCommand request, CancellationToken cancellationToken)
    {
        var item = await dbContext.CommitteeAgendaItems
            .FirstOrDefaultAsync(i => i.Id == request.CommitteeAgendaItemId, cancellationToken);

        if (item is null)
            return Result.Failure(Error.NotFound("CommitteeAgendaItem.NotFound", "That agenda item no longer exists."));

        try
        {
            if (request.Withdraw)
                item.Withdraw(request.Notes);
            else
                item.Defer(request.Notes);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("CommitteeAgendaItem.AlreadyDecided", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Reading -------------------------------------------------------------------------------------

public sealed record FormularyCommitteeMeetingsQuery(Guid? CommitteeId = null, bool ScheduledOnly = false, int Limit = 50)
    : IQuery<Result<IReadOnlyList<FormularyCommitteeMeetingDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:formulary:read";
}

public sealed class FormularyCommitteeMeetingsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<FormularyCommitteeMeetingsQuery, Result<IReadOnlyList<FormularyCommitteeMeetingDto>>>
{
    public async Task<Result<IReadOnlyList<FormularyCommitteeMeetingDto>>> Handle(
        FormularyCommitteeMeetingsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.CommitteeMeetings.AsNoTracking().AsQueryable();

        if (request.CommitteeId is { } committeeId)
            query = query.Where(m => m.CommitteeId == committeeId);

        if (request.ScheduledOnly)
            query = query.Where(m => m.Status == CommitteeMeetingStatus.Scheduled);

        // Materialised before ordering: SQLite will not order by a DateTimeOffset.
        var meetings = (await query.ToListAsync(cancellationToken))
            .OrderByDescending(m => m.ScheduledAt)
            .Take(request.Limit <= 0 ? 50 : request.Limit)
            .ToList();

        if (meetings.Count == 0)
            return Result.Success<IReadOnlyList<FormularyCommitteeMeetingDto>>([]);

        var meetingIds = meetings.Select(m => m.Id).ToList();

        var items = await dbContext.CommitteeAgendaItems.AsNoTracking()
            .Where(i => meetingIds.Contains(i.CommitteeMeetingId) && i.CaseReferenceType == FormularyCommittee.CaseReferenceType)
            .ToListAsync(cancellationToken);

        // Only meetings that actually have a formulary agenda are this module's business; a
        // credentialing meeting is not a pharmacy screen.
        meetings = meetings.Where(m => items.Exists(i => i.CommitteeMeetingId == m.Id)).ToList();

        if (meetings.Count == 0)
            return Result.Success<IReadOnlyList<FormularyCommitteeMeetingDto>>([]);

        var committeeIds = meetings.Select(m => m.CommitteeId).Distinct().ToList();
        var committees = await dbContext.Committees.AsNoTracking()
            .Where(c => committeeIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

        var requestIds = items.Select(i => i.CaseReferenceId).Distinct().ToList();

        var requests = await dbContext.PharmacyAuthorizationRequests.AsNoTracking()
            .Where(r => requestIds.Contains(r.Id))
            .Select(r => new
            {
                r.Id,
                r.Kind,
                r.Status,
                r.MedicationConceptId,
                r.RequestedFormularyStatus,
                r.RationaleNote,
                MedicationName = dbContext.MedicationConcepts
                    .Where(c => c.Id == r.MedicationConceptId).Select(c => c.GenericNameEn).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var requestsById = requests.ToDictionary(r => r.Id);

        var decisionIds = items.Select(i => i.CommitteeDecisionId).OfType<Guid>().Distinct().ToList();

        var decisions = await dbContext.CommitteeDecisions.AsNoTracking()
            .Where(d => decisionIds.Contains(d.Id))
            .Select(d => new { d.Id, d.DecisionSummary, d.DecisionOutcome, d.DecidedAt })
            .ToListAsync(cancellationToken);

        var decisionsById = decisions.ToDictionary(d => d.Id);

        // The minutes, attached through HIS-092 against the meeting.
        var minutes = await dbContext.PharmacyAttachments.AsNoTracking()
            .Where(a => a.OwnerType == PharmacyAttachmentOwner.CommitteeMeeting && meetingIds.Contains(a.OwnerId))
            .Select(a => a.OwnerId)
            .ToListAsync(cancellationToken);

        var withMinutes = minutes.ToHashSet();

        var dtos = meetings.Select(meeting =>
        {
            var agenda = items
                .Where(i => i.CommitteeMeetingId == meeting.Id)
                .OrderBy(i => i.DisplayOrder)
                .Select(item =>
                {
                    var linked = requestsById.GetValueOrDefault(item.CaseReferenceId);
                    var decision = item.CommitteeDecisionId is { } id ? decisionsById.GetValueOrDefault(id) : null;

                    return new FormularyAgendaItemDto(
                        item.Id,
                        item.CommitteeMeetingId,
                        item.CaseReferenceId,
                        item.Title,
                        item.DisplayOrder,
                        item.Status,
                        item.CommitteeDecisionId,
                        item.Notes,
                        linked?.MedicationConceptId,
                        linked?.MedicationName,
                        linked?.Kind ?? PharmacyAuthorizationKind.FormularyChange,
                        linked?.Status ?? PharmacyAuthorizationStatus.Cancelled,
                        linked?.RequestedFormularyStatus,
                        linked?.RationaleNote,
                        decision?.DecisionSummary,
                        decision?.DecisionOutcome,
                        decision?.DecidedAt);
                })
                .ToList();

            return new FormularyCommitteeMeetingDto(
                meeting.Id,
                meeting.CommitteeId,
                committees.GetValueOrDefault(meeting.CommitteeId) ?? string.Empty,
                meeting.ScheduledAt,
                meeting.Status,
                meeting.QuorumRequired,
                agenda.Count,
                agenda.Count(a => a.Status == CommitteeAgendaItemStatus.Pending),
                withMinutes.Contains(meeting.Id),
                agenda);
        }).ToList();

        return Result.Success<IReadOnlyList<FormularyCommitteeMeetingDto>>(dtos);
    }
}

/// <summary>Constants shared between the handlers, the queries and the attachment convention.</summary>
public static class FormularyCommittee
{
    /// <summary>What a formulary agenda item and decision point at, in the shared generic-link convention.</summary>
    public const string CaseReferenceType = "PharmacyAuthorizationRequest";

    /// <summary>
    /// The minutes are a HIS-092 attachment owned by <see cref="PharmacyAttachmentOwner.CommitteeMeeting"/>
    /// and classified <see cref="PharmacyAttachmentClassification.FormularyDecision"/> -- a classification
    /// that already existed and already said "a formulary committee's decision, minutes or evidence
    /// review", so nothing new had to be invented to file them.
    /// </summary>
    public const PharmacyAttachmentOwner MinutesOwnerType = PharmacyAttachmentOwner.CommitteeMeeting;
}
