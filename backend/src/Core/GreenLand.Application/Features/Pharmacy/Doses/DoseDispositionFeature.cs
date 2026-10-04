using FluentValidation;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Features.Pharmacy.Doses;

// ---- Doses after preparation (spec §25, §27; HIS-094) -------------------------------------------
//
// Pharmacy does not write to the MAR: the EMR owns that, and this consumes its events rather than
// arguing with them. What pharmacy owns is the other half of the fact. The ward said a dose was
// held, refused or missed; the medicine for it had already left the pharmacy. Until somebody says
// where it went, the dispensed quantity and the ward drawer disagree, and §27's "BCMA failures
// should not silently alter Pharmacy dispense records" is exactly that disagreement going unnoticed.
//
// Keyed by the administration id, so a replayed event changes nothing.

public sealed record DoseDispositionDto(
    Guid Id,
    Guid MedicationAdministrationId,
    Guid PharmacyOrderId,
    Guid PatientId,
    string PatientName,
    string? Mrn,
    Guid? WardId,
    string? WardName,
    string MedicationDisplay,
    DateTimeOffset ScheduledAt,
    MedicationAdministrationStatus AdministrationStatus,
    DateTimeOffset RecordedAt,
    DoseDispositionAction Action,
    DateTimeOffset? ActionAt,
    Guid? PharmacyReturnId,
    string? Notes,
    bool NeedsReconciliation);

// ---- Inbox --------------------------------------------------------------------------------------

/// <summary>
/// Consumes the EMR's administration events (spec §27; HIS-094), idempotent by administration id.
///
/// A dose whose pharmacy order cannot be found is not an error: the ward may be giving something
/// pharmacy never dispensed — a floor-stock item, a patient's own supply — and pharmacy has nothing
/// to reconcile. Recording those would fill the worklist with doses nobody can act on.
/// </summary>
public sealed class MedicationAdministrationPharmacyIntakeHandler(
    IApplicationDbContext dbContext, IInboxGuard inbox, IDateTimeProvider clock)
    : INotificationHandler<DomainEventNotification<MedicationAdministrationRecordedDomainEvent>>
{
    internal const string InboxSource = "emr";

    internal const string InboxMessageType = "MedicationAdministrationRecorded";

    public async Task Handle(
        DomainEventNotification<MedicationAdministrationRecordedDomainEvent> notification,
        CancellationToken cancellationToken)
    {
        var administrationId = notification.DomainEvent.AdministrationId;

        var administration = await dbContext.MedicationAdministrations.AsNoTracking()
            .Where(a => a.Id == administrationId)
            .Select(a => new { a.Id, a.MedicationOrderId, a.PatientId, a.ScheduledAt, a.Status })
            .FirstOrDefaultAsync(cancellationToken);

        if (administration is null)
            return;

        // The message id carries the status, so a dose given after it was held is a new message
        // rather than one the guard swallows.
        var messageId = $"{administration.Id:N}:{administration.Status}";

        if (await inbox.AlreadyProcessedAsync(messageId, InboxSource, cancellationToken))
            return;

        var pharmacyOrderId = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => o.MedicationOrderId == administration.MedicationOrderId && o.IsCurrentVersion)
            .Select(o => (Guid?)o.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (pharmacyOrderId is not { } orderId)
        {
            // Nothing pharmacy dispensed; nothing to reconcile. Marked processed so it is not
            // reconsidered on every replay.
            await inbox.MarkProcessedAsync(messageId, InboxSource, InboxMessageType, "no-pharmacy-order", cancellationToken);
            return;
        }

        var existing = await dbContext.DoseDispositions
            .FirstOrDefaultAsync(d => d.MedicationAdministrationId == administration.Id, cancellationToken);

        if (existing is null)
        {
            dbContext.DoseDispositions.Add(DoseDisposition.Record(
                administration.Id, orderId, administration.MedicationOrderId, administration.PatientId,
                administration.ScheduledAt, administration.Status, clock.UtcNow));
        }
        else
        {
            existing.UpdateStatus(administration.Status, clock.UtcNow);
        }

        await inbox.MarkProcessedAsync(
            messageId, InboxSource, InboxMessageType, existing is null ? "created" : "updated", cancellationToken);
    }
}

// ---- Worklist ------------------------------------------------------------------------------------

/// <param name="WindowMinutes">How long after the scheduled time a dose is worth chasing. A ward gives medicines in a round.</param>
public sealed record DosesToReconcileQuery(Guid? WardId = null, int WindowMinutes = 60)
    : IQuery<Result<IReadOnlyList<DoseDispositionDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:doses:read";
}

public sealed class DosesToReconcileQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<DosesToReconcileQuery, Result<IReadOnlyList<DoseDispositionDto>>>
{
    public async Task<Result<IReadOnlyList<DoseDispositionDto>>> Handle(
        DosesToReconcileQuery request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;

        var rows = await dbContext.DoseDispositions.AsNoTracking()
            .Where(d => d.Action == DoseDispositionAction.Outstanding)
            .Select(d => new
            {
                Dose = d,
                MedicationDisplay = dbContext.PharmacyOrders.Where(o => o.Id == d.PharmacyOrderId)
                    .Select(o => o.MedicationDisplay).FirstOrDefault(),
                PatientName = dbContext.Patients.Where(p => p.Id == d.PatientId)
                    .Select(p => p.Name.FirstName + " " + p.Name.LastName).FirstOrDefault(),
                Mrn = dbContext.Patients.Where(p => p.Id == d.PatientId).Select(p => p.Mrn).FirstOrDefault(),
                WardId = dbContext.Admissions.Where(a => a.PatientId == d.PatientId && a.Status == AdmissionStatus.Active)
                    .Select(a => (Guid?)a.WardId).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var wardIds = rows.Where(r => r.WardId is not null).Select(r => r.WardId!.Value).Distinct().ToList();

        var wardNames = await dbContext.Wards.AsNoTracking()
            .Where(w => wardIds.Contains(w.Id))
            .ToDictionaryAsync(w => w.Id, w => w.NameEn, cancellationToken);

        // Materialised before the window and the ordering: SQLite cannot compare a DateTimeOffset.
        var items = rows
            .Where(r => r.Dose.NeedsReconciliation)
            .Where(r => DoseReconciliation.IsPastScheduleWindow(r.Dose.ScheduledAt, now, request.WindowMinutes))
            .Where(r => request.WardId is not { } ward || r.WardId == ward)
            .OrderBy(r => r.Dose.ScheduledAt)
            .Select(r => new DoseDispositionDto(
                r.Dose.Id,
                r.Dose.MedicationAdministrationId,
                r.Dose.PharmacyOrderId,
                r.Dose.PatientId,
                r.PatientName ?? string.Empty,
                r.Mrn,
                r.WardId,
                r.WardId is { } id && wardNames.TryGetValue(id, out var name) ? name : null,
                r.MedicationDisplay ?? string.Empty,
                r.Dose.ScheduledAt,
                r.Dose.AdministrationStatus,
                r.Dose.RecordedAt,
                r.Dose.Action,
                r.Dose.ActionAt,
                r.Dose.PharmacyReturnId,
                r.Dose.Notes,
                r.Dose.NeedsReconciliation))
            .ToList();

        return Result.Success<IReadOnlyList<DoseDispositionDto>>(items);
    }
}

// ---- Disposition ----------------------------------------------------------------------------------

/// <summary>
/// Says what happened to a dose the ward did not give (spec §25). The stock movement itself is the
/// return's or the reversal's — this links the dose to it, so the worklist clears because something
/// happened rather than because somebody dismissed it.
/// </summary>
public sealed record RecordDoseDispositionCommand(
    Guid Id,
    DoseDispositionAction Action,
    Guid? PharmacyReturnId = null,
    Guid? ReasonItemId = null,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:doses:reconcile";

    public string EntityName => "DoseDisposition";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Dose {Id} reconciled as {Action}";
}

public sealed class RecordDoseDispositionCommandValidator : AbstractValidator<RecordDoseDispositionCommand>
{
    public RecordDoseDispositionCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Action).IsInEnum().NotEqual(DoseDispositionAction.Outstanding)
            .WithMessage("Outstanding is where a dose starts, not something anybody decides.");
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public sealed class RecordDoseDispositionCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<RecordDoseDispositionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordDoseDispositionCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var dose = await dbContext.DoseDispositions.FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);

        if (dose is null)
            return Result.Failure<Guid>(Error.NotFound("DoseDisposition.NotFound", "The dose does not exist."));

        if (request.PharmacyReturnId is { } returnId
            && !await dbContext.PharmacyReturns.AsNoTracking().AnyAsync(r => r.Id == returnId, cancellationToken))
        {
            return Result.Failure<Guid>(Error.NotFound("PharmacyReturn.NotFound", "The return does not exist."));
        }

        try
        {
            dose.RecordAction(
                request.Action, clock.UtcNow, userId, request.PharmacyReturnId, request.ReasonItemId, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("DoseDisposition.Invalid", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(dose.Id);
    }
}

// ---- Review trigger --------------------------------------------------------------------------------

/// <param name="ShouldReview">Whether the refusals and misses on this order are a pattern rather than an accident.</param>
public sealed record DoseReconciliationSummaryDto(
    Guid PharmacyOrderId,
    int TotalDoses,
    int GivenCount,
    int RefusedOrMissedCount,
    int OutstandingCount,
    int ReturnedCount,
    int WastedCount,
    int ReversedCount,
    int ReviewThreshold,
    bool ShouldReview);

/// <summary>
/// The dose-level picture for one order (spec §25): what the ward did with each dose and what
/// pharmacy did about the ones it did not give. The quantity-level reconciliation lives beside it in
/// <c>GetOrderFulfilmentReconciliationQuery</c>; this is the dose count, which is the number a
/// pharmacist chasing a discrepancy actually works from.
/// </summary>
public sealed record DoseReconciliationSummaryQuery(Guid PharmacyOrderId)
    : IQuery<Result<DoseReconciliationSummaryDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:doses:read";
}

public sealed class DoseReconciliationSummaryQueryHandler(
    IApplicationDbContext dbContext, IOptions<PharmacyOptions> options)
    : IRequestHandler<DoseReconciliationSummaryQuery, Result<DoseReconciliationSummaryDto>>
{
    public async Task<Result<DoseReconciliationSummaryDto>> Handle(
        DoseReconciliationSummaryQuery request, CancellationToken cancellationToken)
    {
        var doses = await dbContext.DoseDispositions.AsNoTracking()
            .Where(d => d.PharmacyOrderId == request.PharmacyOrderId)
            .Select(d => new { d.AdministrationStatus, d.Action })
            .ToListAsync(cancellationToken);

        var refusedOrMissed = doses.Count(d => d.AdministrationStatus is MedicationAdministrationStatus.Refused
            or MedicationAdministrationStatus.Missed);

        var threshold = options.Value.DoseReviewThreshold;

        return Result.Success(new DoseReconciliationSummaryDto(
            request.PharmacyOrderId,
            doses.Count,
            doses.Count(d => d.AdministrationStatus is MedicationAdministrationStatus.Given),
            refusedOrMissed,
            doses.Count(d => DoseReconciliation.WasNotGiven(d.AdministrationStatus)
                             && d.Action is DoseDispositionAction.Outstanding),
            doses.Count(d => d.Action is DoseDispositionAction.Returned),
            doses.Count(d => d.Action is DoseDispositionAction.Wasted),
            doses.Count(d => d.Action is DoseDispositionAction.Reversed),
            threshold,
            DoseReconciliation.ShouldRaiseReview(refusedOrMissed, threshold)));
    }
}
