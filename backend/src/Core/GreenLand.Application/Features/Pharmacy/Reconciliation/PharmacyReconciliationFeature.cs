using FluentValidation;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Reconciliation;

// ---- Pharmacist reconciliation (spec §29; HIS-095) ----------------------------------------------
//
// The EMR reconciles: one row per order, classified by the prescriber. Pharmacy's pass over it is a
// different thing and this is where it lives — where the medication history came from and how much
// it can be trusted, a decision per medicine in pharmacy's own vocabulary, and the ones nobody could
// decide carried as open discrepancies that stop the review being signed off.
//
// The load-bearing rule is that last one. A reconciliation marked complete with an unresolved
// discrepancy reads downstream as "a pharmacist checked this", which is exactly the claim §29 exists
// to make true.

public sealed record PharmacyReconciliationItemDto(
    Guid Id,
    Guid? MedicationOrderId,
    Guid? PharmacyOrderId,
    Guid? MedicationReconciliationId,
    string MedicationDisplay,
    ReconciliationAction Action,
    Guid? ReasonItemId,
    string? ReasonName,
    string? Notes,
    Guid? PrescriberClarificationId,
    string? ClarificationQuestion,
    ClarificationStatus? ClarificationStatus,
    Guid? InterventionId,
    DateTimeOffset? DecidedAt,
    bool IsOpenDiscrepancy);

public sealed record PharmacyReconciliationReviewDto(
    Guid Id,
    Guid PatientId,
    string PatientName,
    string? Mrn,
    Guid EncounterId,
    MedicationTransitionType TransitionType,
    PharmacyReconciliationStatus Status,
    MedicationHistorySource? HistorySource,
    MedicationHistoryConfidence? HistoryConfidence,
    DateTimeOffset? HistoryObtainedAt,
    DateTimeOffset? CompletedAt,
    string? Notes,
    int OpenDiscrepancyCount,
    IReadOnlyList<PharmacyReconciliationItemDto> Items);

// ---- Intake --------------------------------------------------------------------------------------

/// <summary>
/// Mirrors the EMR's reconciliation decisions into pharmacy's review (spec §29; HIS-095), idempotent
/// on the EMR row's id.
///
/// The EMR's classification becomes pharmacy's <em>starting point</em>, not its answer — and an
/// <c>Unknown</c> classification becomes a question rather than a silent Continue, because "nobody
/// knew what this medicine was for" is the discrepancy reconciliation is looking for.
/// </summary>
public sealed class MedicationReconciliationPharmacyIntakeHandler(
    IApplicationDbContext dbContext, IInboxGuard inbox)
    : INotificationHandler<DomainEventNotification<MedicationReconciliationPerformedDomainEvent>>
{
    internal const string InboxSource = "emr";

    internal const string InboxMessageType = "MedicationReconciliationPerformed";

    public async Task Handle(
        DomainEventNotification<MedicationReconciliationPerformedDomainEvent> notification,
        CancellationToken cancellationToken)
    {
        var reconciliationId = notification.DomainEvent.MedicationReconciliationId;
        var messageId = reconciliationId.ToString("N");

        if (await inbox.AlreadyProcessedAsync(messageId, InboxSource, cancellationToken))
            return;

        var row = await dbContext.MedicationReconciliations.AsNoTracking()
            .Where(r => r.Id == reconciliationId)
            .Select(r => new { r.Id, r.PatientId, r.EncounterId, r.MedicationOrderId, r.TransitionType, r.Classification })
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null)
            return;

        var review = await dbContext.PharmacyReconciliationReviews
            .Include(r => r.Items)
            .FirstOrDefaultAsync(
                r => r.PatientId == row.PatientId
                     && r.EncounterId == row.EncounterId
                     && r.TransitionType == row.TransitionType
                     && r.Status == PharmacyReconciliationStatus.InProgress,
                cancellationToken);

        if (review is null)
        {
            review = PharmacyReconciliationReview.Start(row.PatientId, row.EncounterId, row.TransitionType);
            dbContext.PharmacyReconciliationReviews.Add(review);
        }

        var display = await dbContext.MedicationOrders.AsNoTracking()
            .Where(o => o.Id == row.MedicationOrderId)
            .Select(o => o.MedicationName + " " + o.Dose)
            .FirstOrDefaultAsync(cancellationToken) ?? "Unnamed medication";

        var pharmacyOrderId = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => o.MedicationOrderId == row.MedicationOrderId && o.IsCurrentVersion)
            .Select(o => (Guid?)o.Id)
            .FirstOrDefaultAsync(cancellationToken);

        var existing = review.Items.FirstOrDefault(i => i.MedicationOrderId == row.MedicationOrderId);

        if (existing is null)
        {
            var item = review.AddItem(
                display,
                ReconciliationRules.FromClassification(row.Classification),
                row.MedicationOrderId,
                pharmacyOrderId,
                row.Id);

            // The child carries its own Id, so EF infers Modified unless the DbSet is told: the
            // fourth time this bit the pharmacy module (HIS-078, HIS-091 and the two kit editors).
            dbContext.PharmacyReconciliationItems.Add(item);
        }

        await inbox.MarkProcessedAsync(
            messageId, InboxSource, InboxMessageType, existing is null ? "added" : "already-listed", cancellationToken);
    }
}

// ---- Reads ---------------------------------------------------------------------------------------

internal static class ReconciliationReader
{
    internal static async Task<List<PharmacyReconciliationReviewDto>> BuildAsync(
        IApplicationDbContext dbContext,
        IQueryable<PharmacyReconciliationReview> query,
        CancellationToken cancellationToken)
    {
        var rows = await query
            .Select(r => new
            {
                Review = r,
                PatientName = dbContext.Patients.Where(p => p.Id == r.PatientId)
                    .Select(p => p.Name.FirstName + " " + p.Name.LastName).FirstOrDefault(),
                Mrn = dbContext.Patients.Where(p => p.Id == r.PatientId).Select(p => p.Mrn).FirstOrDefault(),
                Items = r.Items.Select(i => new
                {
                    Item = i,
                    ReasonName = i.ReasonItemId == null
                        ? null
                        : dbContext.ClinicalCatalogItems.Where(c => c.Id == i.ReasonItemId).Select(c => c.NameEn).FirstOrDefault(),
                    Question = i.PrescriberClarificationId == null
                        ? null
                        : dbContext.PrescriberClarifications.Where(c => c.Id == i.PrescriberClarificationId)
                            .Select(c => c.Question).FirstOrDefault(),
                    ClarificationStatus = i.PrescriberClarificationId == null
                        ? (ClarificationStatus?)null
                        : dbContext.PrescriberClarifications.Where(c => c.Id == i.PrescriberClarificationId)
                            .Select(c => (ClarificationStatus?)c.Status).FirstOrDefault(),
                }).ToList(),
            })
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => new PharmacyReconciliationReviewDto(
                r.Review.Id,
                r.Review.PatientId,
                r.PatientName ?? string.Empty,
                r.Mrn,
                r.Review.EncounterId,
                r.Review.TransitionType,
                r.Review.Status,
                r.Review.HistorySource,
                r.Review.HistoryConfidence,
                r.Review.HistoryObtainedAt,
                r.Review.CompletedAt,
                r.Review.Notes,
                r.Items.Count(i => i.Item.IsOpenDiscrepancy),
                r.Items
                    .OrderBy(i => i.Item.MedicationDisplay)
                    .Select(i => new PharmacyReconciliationItemDto(
                        i.Item.Id,
                        i.Item.MedicationOrderId,
                        i.Item.PharmacyOrderId,
                        i.Item.MedicationReconciliationId,
                        i.Item.MedicationDisplay,
                        i.Item.Action,
                        i.Item.ReasonItemId,
                        i.ReasonName,
                        i.Item.Notes,
                        i.Item.PrescriberClarificationId,
                        i.Question,
                        i.ClarificationStatus,
                        i.Item.InterventionId,
                        i.Item.DecidedAt,
                        i.Item.IsOpenDiscrepancy))
                    .ToList()))
            .ToList();
    }
}

/// <summary>The reviews a pharmacist still has to finish, discrepancies first.</summary>
public sealed record ReconciliationWorklistQuery(MedicationTransitionType? TransitionType = null, bool OpenOnly = true)
    : IQuery<Result<IReadOnlyList<PharmacyReconciliationReviewDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:reconciliation:read";
}

public sealed class ReconciliationWorklistQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ReconciliationWorklistQuery, Result<IReadOnlyList<PharmacyReconciliationReviewDto>>>
{
    public async Task<Result<IReadOnlyList<PharmacyReconciliationReviewDto>>> Handle(
        ReconciliationWorklistQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PharmacyReconciliationReviews.AsNoTracking().AsQueryable();

        if (request.OpenOnly)
            query = query.Where(r => r.Status == PharmacyReconciliationStatus.InProgress);

        if (request.TransitionType is { } transition)
            query = query.Where(r => r.TransitionType == transition);

        var reviews = await ReconciliationReader.BuildAsync(dbContext, query, cancellationToken);

        // A review with an unanswered question is the one worth opening first.
        var ordered = reviews
            .OrderByDescending(r => r.OpenDiscrepancyCount)
            .ThenBy(r => r.PatientName)
            .ToList();

        return Result.Success<IReadOnlyList<PharmacyReconciliationReviewDto>>(ordered);
    }
}

/// <summary>Every reconciliation review for one patient — the history the patient profile shows (HIS-065).</summary>
public sealed record PatientReconciliationHistoryQuery(Guid PatientId)
    : IQuery<Result<IReadOnlyList<PharmacyReconciliationReviewDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:reconciliation:read";
}

public sealed class PatientReconciliationHistoryQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<PatientReconciliationHistoryQuery, Result<IReadOnlyList<PharmacyReconciliationReviewDto>>>
{
    public async Task<Result<IReadOnlyList<PharmacyReconciliationReviewDto>>> Handle(
        PatientReconciliationHistoryQuery request, CancellationToken cancellationToken)
    {
        var reviews = await ReconciliationReader.BuildAsync(
            dbContext,
            dbContext.PharmacyReconciliationReviews.AsNoTracking().Where(r => r.PatientId == request.PatientId),
            cancellationToken);

        return Result.Success<IReadOnlyList<PharmacyReconciliationReviewDto>>(
            reviews.OrderByDescending(r => r.HistoryObtainedAt ?? r.CompletedAt).ToList());
    }
}

// ---- Writes --------------------------------------------------------------------------------------

/// <summary>Records where the medication history came from and how much it can be trusted (spec §29).</summary>
public sealed record RecordMedicationHistoryCommand(
    Guid ReviewId,
    MedicationHistorySource Source,
    MedicationHistoryConfidence Confidence,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:reconciliation:record";

    public string EntityName => "PharmacyReconciliationReview";

    public string? EntityId => ReviewId.ToString();

    public string? Summary => $"Medication history from {Source} ({Confidence} confidence)";
}

public sealed class RecordMedicationHistoryCommandValidator : AbstractValidator<RecordMedicationHistoryCommand>
{
    public RecordMedicationHistoryCommandValidator()
    {
        RuleFor(x => x.ReviewId).NotEmpty();
        RuleFor(x => x.Source).IsInEnum();
        RuleFor(x => x.Confidence).IsInEnum();
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public sealed class RecordMedicationHistoryCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<RecordMedicationHistoryCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordMedicationHistoryCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var review = await dbContext.PharmacyReconciliationReviews
            .FirstOrDefaultAsync(r => r.Id == request.ReviewId, cancellationToken);

        if (review is null)
            return Result.Failure<Guid>(Error.NotFound("Reconciliation.NotFound", "The review does not exist."));

        try
        {
            review.RecordHistory(request.Source, request.Confidence, clock.UtcNow, userId, request.Notes);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("Reconciliation.Completed", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(review.Id);
    }
}

/// <summary>
/// Records what the pharmacist decided about one medicine (spec §29). Choosing
/// <see cref="ReconciliationAction.NeedsClarification"/> raises the question with the prescriber
/// (spec §16), which is the point: a discrepancy that does not reach anybody is a note.
/// </summary>
public sealed record DecideReconciliationItemCommand(
    Guid ItemId,
    ReconciliationAction Action,
    Guid? ReasonItemId = null,
    string? Notes = null,
    string? Question = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:reconciliation:record";

    public string EntityName => "PharmacyReconciliationItem";

    public string? EntityId => ItemId.ToString();

    public string? Summary => $"Reconciliation decision {Action}";
}

public sealed class DecideReconciliationItemCommandValidator : AbstractValidator<DecideReconciliationItemCommand>
{
    public DecideReconciliationItemCommandValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.Action).IsInEnum();
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.Question).MaximumLength(1000);

        RuleFor(x => x.Question)
            .NotEmpty()
            .When(x => x.Action is ReconciliationAction.NeedsClarification)
            .WithMessage("A question the prescriber can answer is required — 'needs clarification' with no question asks nobody anything.");
    }
}

public sealed class DecideReconciliationItemCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<DecideReconciliationItemCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(DecideReconciliationItemCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var item = await dbContext.PharmacyReconciliationItems
            .FirstOrDefaultAsync(i => i.Id == request.ItemId, cancellationToken);

        if (item is null)
            return Result.Failure<Guid>(Error.NotFound("Reconciliation.ItemNotFound", "The medicine is not on this review."));

        var review = await dbContext.PharmacyReconciliationReviews
            .FirstOrDefaultAsync(r => r.Id == item.PharmacyReconciliationReviewId, cancellationToken);

        if (review is null)
            return Result.Failure<Guid>(Error.NotFound("Reconciliation.NotFound", "The review does not exist."));

        if (review.Status is not PharmacyReconciliationStatus.InProgress)
            return Result.Failure<Guid>(Error.Conflict("Reconciliation.Completed", "The review is completed; a change to it is a new review."));

        if (request.ReasonItemId is { } reasonId
            && !await dbContext.ClinicalCatalogItems.AsNoTracking().AnyAsync(c => c.Id == reasonId, cancellationToken))
        {
            return Result.Failure<Guid>(Error.NotFound("Reconciliation.ReasonNotFound", "The reason does not exist."));
        }

        try
        {
            item.Decide(request.Action, userId, clock.UtcNow, request.ReasonItemId, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Reconciliation.Invalid", ex.Message));
        }

        if (ReconciliationRules.NeedsThePrescriber(request.Action) && item.PrescriberClarificationId is null)
        {
            var raised = await RaiseClarificationAsync(dbContext, review, item, request.Question!, userId, clock.UtcNow, cancellationToken);

            if (raised.IsFailure)
                return Result.Failure<Guid>(raised.FirstError);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(item.Id);
    }

    private static async Task<Result<Guid>> RaiseClarificationAsync(
        IApplicationDbContext dbContext,
        PharmacyReconciliationReview review,
        PharmacyReconciliationItem item,
        string question,
        Guid raisedByUserId,
        DateTimeOffset raisedAt,
        CancellationToken cancellationToken)
    {
        // The question goes on the pharmacy order, because that is what the prescriber's task points
        // at and what the answer has to come back to. A medicine the pharmacy never received cannot
        // carry one, and saying so is better than recording a question that reaches nobody.
        if (item.PharmacyOrderId is not { } pharmacyOrderId)
        {
            return Result.Failure<Guid>(Error.Validation(
                "Reconciliation.NoPharmacyOrder",
                "That medicine is not in the pharmacy queue, so a prescriber question cannot be raised against it. Record the discrepancy as a note, or ask the ward to send the order."));
        }

        var order = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => o.Id == pharmacyOrderId)
            .Select(o => new { o.Id, o.OrderVersion, o.MedicationOrderId })
            .FirstAsync(cancellationToken);

        var prescriberId = await dbContext.MedicationOrders.AsNoTracking()
            .Where(o => o.Id == order.MedicationOrderId)
            .Select(o => (Guid?)o.PrescriberId)
            .FirstOrDefaultAsync(cancellationToken);

        var clarification = PrescriberClarification.Create(
            order.Id,
            order.OrderVersion,
            VerificationIssueType.Other,
            question,
            raisedByUserId,
            raisedAt,
            prescriberId);

        clarification.RaiseRaised(review.PatientId);

        dbContext.PrescriberClarifications.Add(clarification);
        item.AttachClarification(clarification.Id);

        return Result.Success(clarification.Id);
    }
}

/// <summary>Signs the review off. Refused while a medicine still waits on the prescriber (spec §29).</summary>
public sealed record CompleteReconciliationReviewCommand(Guid ReviewId)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:reconciliation:record";

    public string EntityName => "PharmacyReconciliationReview";

    public string? EntityId => ReviewId.ToString();

    public string? Summary => "Reconciliation review completed";
}

public sealed class CompleteReconciliationReviewCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<CompleteReconciliationReviewCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CompleteReconciliationReviewCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var review = await dbContext.PharmacyReconciliationReviews
            .Include(r => r.Items)
            .FirstOrDefaultAsync(r => r.Id == request.ReviewId, cancellationToken);

        if (review is null)
            return Result.Failure<Guid>(Error.NotFound("Reconciliation.NotFound", "The review does not exist."));

        try
        {
            review.Complete(userId, clock.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("Reconciliation.NotCompletable", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(review.Id);
    }
}
