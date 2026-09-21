using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Features.Pharmacy.Orders;

// ---- Stages ----------------------------------------------------------------------------------

/// <summary>
/// The columns of the queue board (HIS-062, extended by HIS-082). A stage is a way of reading a
/// pharmacy order, not a second state machine: every open order maps to exactly one stage, and
/// moving a card runs the domain transition that status already has.
///
/// The first five are the pipeline. The last three are the queues spec §12 asks for by name --
/// modified, held and discontinued orders -- and they are lanes, not steps: a card in one of them is
/// waiting on somebody outside the pharmacy, which is exactly why it must not sit quietly in a
/// pipeline column looking like work in progress.
/// </summary>
public enum QueueStage
{
    New = 1,
    Verifying = 2,
    Preparing = 3,
    Ready = 4,
    Delivered = 5,

    /// <summary>The prescriber changed the order and nobody has picked the new version up yet (§12, §15).</summary>
    Modified = 6,

    /// <summary>Held, by the prescriber or by a verification that parked it (§12).</summary>
    Held = 7,

    /// <summary>Stopped by the prescriber. On the board, briefly, so the pharmacy notices (§12, §15).</summary>
    Discontinued = 8,

    /// <summary>
    /// Every open STAT order, whatever stage it is in (spec §14; HIS-091). A lane rather than a
    /// step: a STAT order is also in New or Verifying, and the point of the lane is that nobody has
    /// to scan five columns to find the one that cannot wait.
    /// </summary>
    Stat = 9,
}

public static class QueueStages
{
    /// <summary>The columns in pipeline order, then the three §12 lanes.</summary>
    public static readonly IReadOnlyList<QueueStage> Ordered =
    [
        QueueStage.New, QueueStage.Verifying, QueueStage.Preparing, QueueStage.Ready, QueueStage.Delivered,
        QueueStage.Modified, QueueStage.Held, QueueStage.Discontinued,
    ];

    /// <summary>
    /// The stages a STAT order is still work in the pharmacy. Delivered and Discontinued are done
    /// with, and a lane that kept them would grow all shift and stop being read.
    /// </summary>
    public static readonly IReadOnlyList<QueueStage> StatLaneStages =
    [
        QueueStage.New, QueueStage.Verifying, QueueStage.Preparing, QueueStage.Ready,
        QueueStage.Modified, QueueStage.Held,
    ];

    /// <summary>
    /// Which statuses a column holds. A clarification is still the pharmacist's problem, so it sits
    /// in Verifying rather than vanishing; a partial fill has a remainder to prepare, so it is
    /// Preparing; Delivered is only the fully dispensed. Rejected, Cancelled and Superseded are off
    /// the board.
    ///
    /// New and Modified share a status: both hold <see cref="PharmacyOrderStatus.Received"/>, split
    /// by whether the order is a later version. Callers that count by status must therefore use
    /// <see cref="StageOf(PharmacyOrderStatus, bool)"/> rather than these lists alone.
    /// </summary>
    public static IReadOnlyList<PharmacyOrderStatus> StatusesOf(QueueStage stage) => stage switch
    {
        QueueStage.New => [PharmacyOrderStatus.Received],
        QueueStage.Modified => [PharmacyOrderStatus.Received],
        QueueStage.Verifying => [PharmacyOrderStatus.UnderReview, PharmacyOrderStatus.WaitingForClarification],
        QueueStage.Preparing => [PharmacyOrderStatus.ReadyForPreparation, PharmacyOrderStatus.PartiallyDispensed],
        QueueStage.Ready => [PharmacyOrderStatus.Prepared, PharmacyOrderStatus.ReadyForPickup],
        QueueStage.Delivered => [PharmacyOrderStatus.Dispensed],
        QueueStage.Held => [PharmacyOrderStatus.OnHold],
        QueueStage.Discontinued => [PharmacyOrderStatus.Discontinued],
        _ => [],
    };

    /// <summary>
    /// Where a card belongs. <paramref name="isAmendedVersion"/> is what separates a brand new order
    /// from one the prescriber has just rewritten: both are Received and both need a pharmacist, but
    /// only one of them may already have doses on the ward under its previous text.
    /// </summary>
    public static QueueStage? StageOf(PharmacyOrderStatus status, bool isAmendedVersion = false) => status switch
    {
        PharmacyOrderStatus.Received => isAmendedVersion ? QueueStage.Modified : QueueStage.New,
        PharmacyOrderStatus.UnderReview or PharmacyOrderStatus.WaitingForClarification => QueueStage.Verifying,
        PharmacyOrderStatus.ReadyForPreparation or PharmacyOrderStatus.PartiallyDispensed => QueueStage.Preparing,
        PharmacyOrderStatus.Prepared or PharmacyOrderStatus.ReadyForPickup => QueueStage.Ready,
        PharmacyOrderStatus.Dispensed => QueueStage.Delivered,
        PharmacyOrderStatus.OnHold => QueueStage.Held,
        PharmacyOrderStatus.Discontinued => QueueStage.Discontinued,
        _ => null,
    };

    /// <summary>The stage SLA in minutes for a priority, or null when that stage is never late.</summary>
    public static int? SlaMinutes(QueueSlaOptions options, OrderPriority priority, QueueStage stage)
    {
        var tier = priority switch
        {
            OrderPriority.Stat => options.Stat,
            OrderPriority.Urgent => options.Urgent,
            _ => options.Routine,
        };

        return stage switch
        {
            // A rewritten order is judged by the same clock as a new one: the patient has been
            // waiting since the prescriber changed their mind, not since the pharmacy noticed.
            QueueStage.New or QueueStage.Modified => tier.New,
            QueueStage.Verifying => tier.Verifying,
            QueueStage.Preparing => tier.Preparing,
            QueueStage.Ready => tier.Ready,

            // Held and discontinued orders wait on somebody outside the pharmacy; there is no
            // pharmacy SLA to breach, and colouring them red would only teach people to ignore red.
            _ => null,
        };
    }

    public static int PriorityRank(OrderPriority priority) => priority switch
    {
        OrderPriority.Stat => 0,
        OrderPriority.Urgent => 1,
        _ => 2,
    };
}

// ---- DTOs ------------------------------------------------------------------------------------

/// <summary>One card. What a pharmacist needs to pick it up: who, what, how urgent, how long it has waited.</summary>
public sealed record QueueBoardCardDto(
    Guid Id,
    Guid PatientId,
    string PatientName,
    string? PatientMrn,
    string MedicationDisplay,
    string? DoseDisplay,
    string? FrequencyDisplay,
    OrderPriority Priority,
    PharmacyOrderStatus Status,
    QueueStage Stage,
    int OrderVersion,
    DateTimeOffset ReceivedAt,
    DateTimeOffset StatusChangedAt,
    /// <summary>Minutes since the order arrived.</summary>
    int AgeMinutes,
    /// <summary>Minutes in the current stage.</summary>
    int StageMinutes,
    /// <summary>The stage SLA for this priority; null when the stage is never late.</summary>
    int? SlaMinutes,
    bool IsSlaBreached,
    Guid? PharmacyLocationId,
    string? PharmacyLocationName,
    Guid? MedicationConceptId,
    bool IsControlled,
    bool IsHighAlert,
    bool IsVerifiedForCurrentVersion,
    int OpenClarificationCount,
    decimal? RemainingQuantity,
    Guid? StockReservationId = null,
    Guid? StockIssuePendingDispenseId = null,
    /* HIS-082: what the prescriber changed, for the Modified lane's card. Null on a first version. */
    PharmacyOrderAmendmentDto? Amendment = null,
    /* HIS-082: why the order was stopped, for the Discontinued lane's card. */
    string? AmendmentReason = null);

/// <summary>One column: the true count (grouped in SQL) and the first cards, urgency-first then oldest-first.</summary>
public sealed record QueueBoardStageDto(
    QueueStage Stage,
    int Count,
    int BreachedCount,
    IReadOnlyList<QueueBoardCardDto> Cards);

/// <summary>The SLA matrix the board is judged against, so the client can show it rather than guess it.</summary>
public sealed record QueueBoardSlaDto(OrderPriority Priority, QueueStage Stage, int? Minutes);

public sealed record QueueBoardDto(
    IReadOnlyList<QueueBoardStageDto> Stages,
    IReadOnlyList<QueueBoardSlaDto> Sla,
    DateTimeOffset GeneratedAt);

/// <summary>What happened to each order of a bulk action: moved or verified, or refused and why.</summary>
public sealed record QueueBoardActionOutcomeDto(Guid PharmacyOrderId, bool Succeeded, string? Code, string? Message);

public sealed record QueueBoardActionResultDto(
    IReadOnlyList<QueueBoardActionOutcomeDto> Outcomes)
{
    public int SucceededCount => Outcomes.Count(o => o.Succeeded);

    public int RefusedCount => Outcomes.Count(o => !o.Succeeded);
}

// ---- Facility scope --------------------------------------------------------------------------

/// <summary>
/// The pharmacy flavour of <see cref="IFacilityScopedReportQuery"/>: an order is in a facility through
/// the pharmacy location that took it (location → warehouse → facility). An order no location has
/// taken yet is shown everywhere -- somebody has to route it, and there is no site to hide it from.
/// </summary>
public interface IPharmacyFacilityScopedQuery : IFacilityScopedReportQuery
{
    string IFacilityScopedReportQuery.CrossFacilityPermissionCode => "pharmacy:orders:cross-facility:read";
}

// ---- Board query -----------------------------------------------------------------------------

/// <summary>
/// The dispensing pipeline as five columns (HIS-062): one grouped count per status so the column
/// header is right past the card limit, then one bounded read of the open orders for the cards.
/// Delivered shows only today's, otherwise the column would grow without end.
/// </summary>
public sealed record GetQueueBoardQuery(
    Guid? PharmacyLocationId = null,
    string? Search = null,
    int CardsPerStage = 50) : IQuery<Result<QueueBoardDto>>, IRequirePermission, IPharmacyFacilityScopedQuery
{
    public string PermissionCode => "pharmacy:orders:read";

    /// <summary>Set by FacilityScopeBehavior for a restricted caller; a test may set it directly.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class GetQueueBoardQueryValidator : AbstractValidator<GetQueueBoardQuery>
{
    public GetQueueBoardQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.CardsPerStage).InclusiveBetween(1, 200);
    }
}

public sealed class GetQueueBoardQueryHandler(
    IApplicationDbContext dbContext, IDateTimeProvider clock, IOptions<PharmacyOptions> options)
    : IRequestHandler<GetQueueBoardQuery, Result<QueueBoardDto>>
{
    public async Task<Result<QueueBoardDto>> Handle(GetQueueBoardQuery request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var startOfToday = new DateTimeOffset(today.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

        var scoped = QueueBoardReader.Scope(dbContext, request, startOfToday);

        // The counts, grouped in SQL: the header says how many are really there, however many cards fit.
        var counts = await QueueBoardReader.CountsByStatusQuery(scoped)
            .ToListAsync(cancellationToken);

        // The cards: one bounded read. Ordering is priority rank (a CASE) then arrival; the per-stage
        // cut happens in memory because SQLite cannot ORDER BY a DateTimeOffset and the read is
        // already bounded.
        var limit = request.CardsPerStage * QueueStages.Ordered.Count;
        var rows = await PharmacyQueueProjection.BuildAsync(
            dbContext,
            scoped.OrderBy(o => o.Priority == OrderPriority.Stat ? 0 : o.Priority == OrderPriority.Urgent ? 1 : 2).Take(limit),
            today,
            cancellationToken);

        var statusChangedAt = await scoped
            .Select(o => new { o.Id, o.StatusChangedAt })
            .ToDictionaryAsync(o => o.Id, o => o.StatusChangedAt, cancellationToken);

        var sla = options.Value.QueueSla;

        var cards = rows
            .Select(r => ToCard(r, statusChangedAt.GetValueOrDefault(r.Id, r.ReceivedAt), now, sla))
            .Where(c => c is not null)
            .Select(c => c!)
            .OrderBy(c => QueueStages.PriorityRank(c.Priority))
            .ThenBy(c => c.ReceivedAt)
            .ToList();

        var stages = QueueStages.Ordered.Select(stage =>
        {
            var count = counts
                .Where(c => QueueStages.StageOf(c.Status, c.IsAmendedVersion) == stage)
                .Sum(c => c.Count);
            var stageCards = cards.Where(c => c.Stage == stage).Take(request.CardsPerStage).ToList();
            return new QueueBoardStageDto(stage, count, stageCards.Count(c => c.IsSlaBreached), stageCards);
        }).ToList();

        // The STAT lane: the same cards again, gathered (spec §14; HIS-091). Its SLA is whichever
        // stage each card is actually in, which is already on the card -- a lane with an SLA of its
        // own would be a second answer to the same question.
        var statCards = cards
            .Where(c => c.Priority == OrderPriority.Stat && QueueStages.StatLaneStages.Contains(c.Stage))
            .Take(request.CardsPerStage)
            .ToList();

        var statCount = counts
            .Where(c => QueueStages.StageOf(c.Status, c.IsAmendedVersion) is { } stage
                        && QueueStages.StatLaneStages.Contains(stage))
            .Sum(c => c.StatCount);

        stages.Add(new QueueBoardStageDto(
            QueueStage.Stat, statCount, statCards.Count(c => c.IsSlaBreached), statCards));

        var matrix = new[] { OrderPriority.Stat, OrderPriority.Urgent, OrderPriority.Routine }
            .SelectMany(p => QueueStages.Ordered.Select(s => new QueueBoardSlaDto(p, s, QueueStages.SlaMinutes(sla, p, s))))
            .ToList();

        return Result.Success(new QueueBoardDto(stages, matrix, now));
    }

    private static QueueBoardCardDto? ToCard(PharmacyQueueItemDto row, DateTimeOffset statusChangedAt, DateTimeOffset now, QueueSlaOptions sla)
    {
        if (QueueStages.StageOf(row.Status, row.OrderVersion > 1) is not { } stage)
            return null;

        var slaMinutes = QueueStages.SlaMinutes(sla, row.Priority, stage);
        var stageMinutes = Minutes(now - statusChangedAt);

        return new QueueBoardCardDto(
            row.Id,
            row.PatientId,
            row.PatientName,
            row.PatientMrn,
            row.MedicationDisplay,
            row.DoseDisplay,
            row.FrequencyDisplay,
            row.Priority,
            row.Status,
            stage,
            row.OrderVersion,
            row.ReceivedAt,
            statusChangedAt,
            Minutes(now - row.ReceivedAt),
            stageMinutes,
            slaMinutes,
            slaMinutes is { } limit && stageMinutes > limit,
            row.PharmacyLocationId,
            row.PharmacyLocationName,
            row.MedicationConceptId,
            row.IsControlled,
            row.IsHighAlert,
            row.IsVerifiedForCurrentVersion,
            row.OpenClarificationCount,
            row.RemainingQuantity,
            row.StockReservationId,
            row.StockIssuePendingDispenseId,
            row.Amendment,
            row.AmendmentReason);
    }

    private static int Minutes(TimeSpan span) => (int)Math.Max(0, Math.Floor(span.TotalMinutes));
}

/// <summary>The board's two reads, exposed so the shape test can print their SQL.</summary>
public static class QueueBoardReader
{
    /// <summary>
    /// A column's true size, grouped in SQL. <paramref name="IsAmendedVersion"/> rides along because
    /// New and Modified hold the same status and are told apart only by the version (HIS-082).
    /// </summary>
    /// <param name="StatCount">How many of the same group are STAT, for the HIS-091 lane header.</param>
    public sealed record StatusCount(PharmacyOrderStatus Status, bool IsAmendedVersion, int Count, int StatCount = 0);

    public static IQueryable<PharmacyOrder> Scope(IApplicationDbContext dbContext, GetQueueBoardQuery request, DateTimeOffset startOfToday)
    {
        var query = dbContext.PharmacyOrders.AsNoTracking()
            // Superseded versions are history; the live version of the same order is on the board
            // beside them (HIS-082).
            .Where(o => o.IsCurrentVersion)
            .Where(o => o.Status != PharmacyOrderStatus.Cancelled && o.Status != PharmacyOrderStatus.Rejected)
            .Where(o => o.Status != PharmacyOrderStatus.Dispensed || o.StatusChangedAt >= startOfToday)
            // Discontinued orders are shown for the day they were stopped, for the same reason as
            // Delivered: the lane is there to be noticed, not to become an archive.
            .Where(o => o.Status != PharmacyOrderStatus.Discontinued || o.StatusChangedAt >= startOfToday);

        if (request.PharmacyLocationId is { } locationId)
            query = query.Where(o => o.PharmacyLocationId == locationId);

        if (request.FacilityId is { } facilityId)
        {
            var locationIds = dbContext.PharmacyLocations
                .Where(l => dbContext.Warehouses.Any(w => w.Id == l.WarehouseId && w.FacilityId == facilityId))
                .Select(l => (Guid?)l.Id);

            query = query.Where(o => o.PharmacyLocationId == null || locationIds.Contains(o.PharmacyLocationId));
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(o => o.MedicationDisplay.ToLower().Contains(term)
                                     || dbContext.Patients.Any(p => p.Id == o.PatientId
                                                                    && (p.Mrn.ToLower().Contains(term)
                                                                        || p.Name.LastName.ToLower().Contains(term))));
        }

        return query;
    }

    public static IQueryable<StatusCount> CountsByStatusQuery(IQueryable<PharmacyOrder> scoped) =>
        scoped
            .GroupBy(o => new { o.Status, IsAmendedVersion = o.OrderVersion > 1 })
            .Select(g => new StatusCount(
                g.Key.Status,
                g.Key.IsAmendedVersion,
                g.Count(),
                // Counted in the same grouped read rather than a second query: the STAT lane's
                // header has to be right past the card limit for the same reason every other
                // column's does (HIS-091).
                g.Count(o => o.Priority == OrderPriority.Stat)));
}

// ---- Move (drag) -----------------------------------------------------------------------------

/// <summary>
/// A card dropped in another column (HIS-062), for one order or a selection. The move is the domain
/// transition that status already has; where a column needs a decision this command cannot make --
/// Preparing needs a pharmacist's verification, Delivered needs a dispense against stock -- the order
/// is refused with a code the board turns into a toast, never quietly stamped.
/// </summary>
public sealed record MoveQueueOrdersCommand(IReadOnlyList<Guid> PharmacyOrderIds, QueueStage TargetStage)
    : ICommand<Result<QueueBoardActionResultDto>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:orders:progress";

    public string EntityName => "PharmacyOrder";

    public string? EntityId => PharmacyOrderIds.Count == 1 ? PharmacyOrderIds[0].ToString() : null;

    public string? Summary => $"{PharmacyOrderIds.Count} pharmacy order(s) moved to {TargetStage} on the queue board";
}

public sealed class MoveQueueOrdersCommandValidator : AbstractValidator<MoveQueueOrdersCommand>
{
    public MoveQueueOrdersCommandValidator()
    {
        RuleFor(x => x.PharmacyOrderIds).NotEmpty().Must(ids => ids.Count <= 100)
            .WithMessage("Move at most 100 orders at once.");
        RuleForEach(x => x.PharmacyOrderIds).NotEmpty();
        RuleFor(x => x.TargetStage).IsInEnum();
    }
}

public sealed class MoveQueueOrdersCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<MoveQueueOrdersCommand, Result<QueueBoardActionResultDto>>
{
    public async Task<Result<QueueBoardActionResultDto>> Handle(MoveQueueOrdersCommand request, CancellationToken cancellationToken)
    {
        var ids = request.PharmacyOrderIds.Distinct().ToList();
        var orders = await dbContext.PharmacyOrders
            .Where(o => ids.Contains(o.Id))
            .ToDictionaryAsync(o => o.Id, cancellationToken);

        var now = clock.UtcNow;
        var outcomes = new List<QueueBoardActionOutcomeDto>(ids.Count);

        foreach (var id in ids)
        {
            if (!orders.TryGetValue(id, out var order))
            {
                outcomes.Add(new QueueBoardActionOutcomeDto(id, false, "PharmacyOrder.NotFound", "The order no longer exists."));
                continue;
            }

            var verified = request.TargetStage == QueueStage.Preparing
                && await dbContext.PharmacyVerifications.AnyAsync(
                    v => v.PharmacyOrderId == order.Id && v.OrderVersion == order.OrderVersion
                         && (v.Outcome == VerificationOutcome.Verified || v.Outcome == VerificationOutcome.VerifiedWithIntervention),
                    cancellationToken);

            outcomes.Add(Move(order, request.TargetStage, verified, now));
        }

        if (outcomes.Any(o => o.Succeeded))
            await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new QueueBoardActionResultDto(outcomes));
    }

    /// <summary>
    /// The column → transition table. Kept static and total so the drag refusal test can read every
    /// row of it without a database.
    /// </summary>
    public static QueueBoardActionOutcomeDto Move(PharmacyOrder order, QueueStage target, bool verifiedForCurrentVersion, DateTimeOffset at)
    {
        // Ready is two statuses deep, so a card already there still has one move left in it (Prepared
        // → ReadyForPickup); any other same-column drop is a no-op, not a refusal.
        var alreadyThere = QueueStages.StageOf(order.Status, order.OrderVersion > 1) == target
            && !(target == QueueStage.Ready && order.Status == PharmacyOrderStatus.Prepared);
        if (alreadyThere)
            return new QueueBoardActionOutcomeDto(order.Id, true, null, null);

        try
        {
            switch (target)
            {
                case QueueStage.New:
                    return Refused(order, "PharmacyOrder.CannotReturnToNew",
                        "An order only returns to New when the prescriber amends it.");

                case QueueStage.Verifying:
                    order.MarkUnderReview(at);
                    return Moved(order);

                case QueueStage.Preparing:
                    if (!verifiedForCurrentVersion)
                    {
                        return Refused(order, "PharmacyOrder.VerificationRequired",
                            "Preparing needs a pharmacist's verification of this order version: open the order review.");
                    }

                    order.MarkReadyForPreparation(at);
                    return Moved(order);

                case QueueStage.Ready:
                    if (order.Status == PharmacyOrderStatus.Prepared)
                        order.MarkReadyForPickup(at);
                    else
                        order.MarkPrepared(at);
                    return Moved(order);

                case QueueStage.Delivered:
                    return Refused(order, "PharmacyOrder.DispenseRequired",
                        "Delivered is recorded by finalizing a dispense against stock, not by moving the card.");

                // The three §12 lanes say what the prescriber decided, and the prescriber decides it
                // in the EMR. A card can be dragged *out* of Held -- that is a pharmacist picking the
                // order back up -- but never into one of them from the board (HIS-082).
                case QueueStage.Modified:
                    return Refused(order, "PharmacyOrder.AmendmentIsClinical",
                        "An order becomes a new version when the prescriber amends it in the clinical record.");

                case QueueStage.Held:
                    order.MarkOnHold(at);
                    return Moved(order);

                case QueueStage.Discontinued:
                    return Refused(order, "PharmacyOrder.DiscontinuationIsClinical",
                        "Only the prescriber discontinues an order; pharmacy records the stop, it does not make it.");

                default:
                    return Refused(order, "PharmacyOrder.UnknownStage", "Unknown board stage.");
            }
        }
        catch (InvalidOperationException ex)
        {
            return Refused(order, "PharmacyOrder.InvalidTransition", ex.Message);
        }
    }

    private static QueueBoardActionOutcomeDto Moved(PharmacyOrder order) => new(order.Id, true, null, null);

    private static QueueBoardActionOutcomeDto Refused(PharmacyOrder order, string code, string message) => new(order.Id, false, code, message);
}

// ---- Bulk verify -----------------------------------------------------------------------------

/// <summary>
/// "Verify" on a selection (HIS-062). A verification is a pharmacist's signature on the safety
/// context, so the bulk path only signs what has nothing in it to read: a mapped medication, no
/// decision-support finding, no allergy on file, not controlled, high-alert or hazardous, no formulary
/// approval or antimicrobial restriction, no open clarification, no look-alike sibling and nothing
/// stale in the patient's parameters. Anything else is refused per order and sent to the review
/// screen, where the findings are on screen to be judged.
/// </summary>
public sealed record BulkVerifyQueueOrdersCommand(IReadOnlyList<Guid> PharmacyOrderIds)
    : ICommand<Result<QueueBoardActionResultDto>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:verification:perform";

    public string EntityName => "PharmacyVerification";

    public string? Summary => $"{PharmacyOrderIds.Count} pharmacy order(s) verified from the queue board";
}

public sealed class BulkVerifyQueueOrdersCommandValidator : AbstractValidator<BulkVerifyQueueOrdersCommand>
{
    public BulkVerifyQueueOrdersCommandValidator()
    {
        RuleFor(x => x.PharmacyOrderIds).NotEmpty().Must(ids => ids.Count <= 50)
            .WithMessage("Verify at most 50 orders at once.");
        RuleForEach(x => x.PharmacyOrderIds).NotEmpty();
    }
}

public sealed class BulkVerifyQueueOrdersCommandHandler(ISender sender)
    : IRequestHandler<BulkVerifyQueueOrdersCommand, Result<QueueBoardActionResultDto>>
{
    public const string BoardNote = "Verified from the queue board: no findings, allergies, restrictions or stale parameters at the time of review.";

    public async Task<Result<QueueBoardActionResultDto>> Handle(BulkVerifyQueueOrdersCommand request, CancellationToken cancellationToken)
    {
        var outcomes = new List<QueueBoardActionOutcomeDto>();

        foreach (var id in request.PharmacyOrderIds.Distinct())
        {
            var context = await sender.Send(new GetVerificationContextQuery(id), cancellationToken);
            if (context.IsFailure)
            {
                outcomes.Add(new QueueBoardActionOutcomeDto(id, false, context.FirstError.Code, context.FirstError.Message));
                continue;
            }

            if (NeedsTheReviewScreen(context.Value) is { } reason)
            {
                outcomes.Add(new QueueBoardActionOutcomeDto(id, false, "PharmacyVerification.ReviewRequired", reason));
                continue;
            }

            var verified = await sender.Send(
                new VerifyPharmacyOrderCommand(id, context.Value.OrderVersion, VerificationOutcome.Verified, BoardNote, false, null),
                cancellationToken);

            outcomes.Add(verified.IsSuccess
                ? new QueueBoardActionOutcomeDto(id, true, null, null)
                : new QueueBoardActionOutcomeDto(id, false, verified.FirstError.Code, verified.FirstError.Message));
        }

        return Result.Success(new QueueBoardActionResultDto(outcomes));
    }

    /// <summary>Why this order cannot be signed without reading it, or null when it can.</summary>
    public static string? NeedsTheReviewScreen(VerificationContextDto context)
    {
        if (context.MedicationConceptId is null)
            return "The medication is not mapped to the catalogue.";
        if (context.DecisionSupportUnavailable)
            return "Decision support is unavailable; the review must say so explicitly.";
        if (context.DecisionSupportFindings.Any(f => !f.AlreadyOverridden))
            return "Decision support raised findings that need a pharmacist's judgement.";
        if (context.ActiveAllergies.Count > 0)
            return "The patient has allergies on file.";
        if (context.IsControlled || context.IsHighAlert || context.IsHazardous)
            return "Controlled, high-alert and hazardous medications are verified one at a time.";
        if (context.RequiresFormularyApproval)
            return "The formulary requires an approval for this medication.";
        if (context.AntimicrobialLevel is AntimicrobialRestrictionLevel.Restricted or AntimicrobialRestrictionLevel.ApprovalRequired)
            return "This antimicrobial is restricted.";
        if (context.OpenClarifications.Count > 0)
            return "A prescriber clarification is still open.";
        if (context.LasaSiblings.Count > 0)
            return "This medication has look-alike/sound-alike siblings to check.";
        if (context.PatientParameters.VerificationBlocked)
            return "A patient parameter the medication needs is missing or stale.";
        if (context.LatestVerification is { AppliesToCurrentOrderVersion: true })
            return "This order version is already verified.";
        return null;
    }
}
