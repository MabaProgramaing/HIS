using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Integration;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Governance;

// ---- Break-glass and integration diagnostics (spec §47, §51; HIS-099) ---------------------------
//
// Two things a module only notices it lacks after something has gone wrong: a record of who read a
// chart they had no reason to read, and a way to see whether its messages are actually moving.

// ---- Break-glass -----------------------------------------------------------------------------------

public sealed record BreakGlassAccessDto(
    Guid Id,
    Guid AppUserId,
    string UserName,
    Guid PatientId,
    string PatientName,
    string? Mrn,
    string Reason,
    string? ReasonName,
    DateTimeOffset OpenedAt,
    DateTimeOffset ExpiresAt,
    bool IsOpen,
    bool NeedsReview,
    BreakGlassReviewOutcome? ReviewOutcome,
    DateTimeOffset? ReviewedAt,
    string? ReviewedByName,
    string? ReviewNote);

/// <summary>
/// Whether this pharmacist may read this patient's profile without breaking glass (spec §47).
///
/// A static gate, like the module's other checks. The rule is a working relationship — an order that
/// reached pharmacy — rather than a facility boundary: a pharmacist covering another site at night
/// is doing their job, and a pharmacist opening the chart of somebody with no pharmacy order at all
/// is the case worth asking about.
/// </summary>
public static class BreakGlassGate
{
    /// <summary>Null when the profile may be read; an error naming what is needed when it may not.</summary>
    public static async Task<Error?> CheckAsync(
        IApplicationDbContext dbContext,
        Guid appUserId,
        Guid patientId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var hasOrder = await dbContext.PharmacyOrders.AsNoTracking()
            .AnyAsync(o => o.PatientId == patientId, cancellationToken);

        if (!BreakGlassRules.RequiresBreakGlass(hasOrder))
            return null;

        // The window is compared after materialising: SQLite cannot compare a DateTimeOffset, and
        // one user's glass on one patient is a handful of rows.
        var windows = await dbContext.PharmacyBreakGlassAccesses.AsNoTracking()
            .Where(a => a.AppUserId == appUserId && a.PatientId == patientId)
            .Select(a => new { a.OpenedAt, a.ExpiresAt })
            .ToListAsync(cancellationToken);

        var open = windows.Any(w => now >= w.OpenedAt && now < w.ExpiresAt);

        return open
            ? null
            : Error.Forbidden(
                "Pharmacy.BreakGlassRequired",
                "This patient has no pharmacy order. Opening their medication profile is recorded and reviewed; "
                + "say why you need it.");
    }
}

/// <summary>Opens a patient's profile with a reason, time-boxed and reviewable (spec §47).</summary>
public sealed record OpenBreakGlassAccessCommand(Guid PatientId, string Reason, Guid? ReasonItemId = null)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:orders:read";

    public string EntityName => "PharmacyBreakGlassAccess";

    public string? EntityId => PatientId.ToString();

    public string? Summary => "Break-glass access to a medication profile";
}

public sealed class OpenBreakGlassAccessCommandValidator : AbstractValidator<OpenBreakGlassAccessCommand>
{
    public OpenBreakGlassAccessCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.Reason)
            .NotEmpty()
            .MinimumLength(BreakGlassRules.MinimumReasonLength)
            .MaximumLength(2000)
            .WithMessage("The reason has to say something a reviewer can read afterwards.");
    }
}

public sealed class OpenBreakGlassAccessCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<OpenBreakGlassAccessCommand, Result<Guid>>
{
    /// <summary>The clinical catalog the coded reason comes from (shared with the EMR's break-glass).</summary>
    public const string BreakGlassReasonCatalog = "reason-break-glass";

    public async Task<Result<Guid>> Handle(OpenBreakGlassAccessCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        if (!await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == request.PatientId, cancellationToken))
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", "The patient does not exist."));

        // The coded reason is optional, but when given it has to be one of the hospital's break-glass
        // reasons -- a reviewer filtering by reason must not meet a cancellation code here.
        if (request.ReasonItemId is { } reasonItemId)
        {
            var reasonValid = await dbContext.ClinicalCatalogItems.AsNoTracking()
                .AnyAsync(
                    i => i.Id == reasonItemId
                         && i.IsActive
                         && dbContext.ClinicalCatalogs.Any(c => c.Id == i.CatalogId && c.Code == BreakGlassReasonCatalog),
                    cancellationToken);

            if (!reasonValid)
                return Result.Failure<Guid>(Error.Validation("BreakGlass.InvalidReason", "The selected reason is not a break-glass reason."));
        }

        PharmacyBreakGlassAccess access;

        try
        {
            access = PharmacyBreakGlassAccess.Open(
                userId, request.PatientId, request.Reason, clock.UtcNow, reasonItemId: request.ReasonItemId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("BreakGlass.Invalid", ex.Message));
        }

        dbContext.PharmacyBreakGlassAccesses.Add(access);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(access.Id);
    }
}

/// <summary>The accesses waiting for somebody to read the reason (spec §47).</summary>
public sealed record BreakGlassReviewQuery(bool UnreviewedOnly = true, int Limit = 200)
    : IQuery<Result<IReadOnlyList<BreakGlassAccessDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:break-glass:review";
}

public sealed class BreakGlassReviewQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<BreakGlassReviewQuery, Result<IReadOnlyList<BreakGlassAccessDto>>>
{
    public async Task<Result<IReadOnlyList<BreakGlassAccessDto>>> Handle(
        BreakGlassReviewQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PharmacyBreakGlassAccesses.AsNoTracking().AsQueryable();

        if (request.UnreviewedOnly)
            query = query.Where(a => a.ReviewedAt == null);

        var rows = await query
            .Select(a => new
            {
                Access = a,
                UserName = dbContext.AppUsers.Where(u => u.Id == a.AppUserId)
                    .Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
                PatientName = dbContext.Patients.Where(p => p.Id == a.PatientId)
                    .Select(p => p.Name.FirstName + " " + p.Name.LastName).FirstOrDefault(),
                Mrn = dbContext.Patients.Where(p => p.Id == a.PatientId).Select(p => p.Mrn).FirstOrDefault(),
                ReasonName = a.ReasonItemId == null
                    ? null
                    : dbContext.ClinicalCatalogItems.Where(i => i.Id == a.ReasonItemId).Select(i => i.NameEn).FirstOrDefault(),
                ReviewedByName = a.ReviewedByUserId == null
                    ? null
                    : dbContext.AppUsers.Where(u => u.Id == a.ReviewedByUserId)
                        .Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var now = clock.UtcNow;

        // Materialised before the ordering: SQLite cannot ORDER BY a DateTimeOffset.
        var items = rows
            .OrderByDescending(r => r.Access.NeedsReview)
            .ThenByDescending(r => r.Access.OpenedAt)
            .Take(request.Limit)
            .Select(r => new BreakGlassAccessDto(
                r.Access.Id,
                r.Access.AppUserId,
                r.UserName ?? string.Empty,
                r.Access.PatientId,
                r.PatientName ?? string.Empty,
                r.Mrn,
                r.Access.Reason,
                r.ReasonName,
                r.Access.OpenedAt,
                r.Access.ExpiresAt,
                r.Access.IsOpenAt(now),
                r.Access.NeedsReview,
                r.Access.ReviewOutcome,
                r.Access.ReviewedAt,
                r.ReviewedByName,
                r.Access.ReviewNote))
            .ToList();

        return Result.Success<IReadOnlyList<BreakGlassAccessDto>>(items);
    }
}

/// <summary>The safety officer's verdict. Anything but "appropriate" needs a note (spec §47).</summary>
public sealed record ReviewBreakGlassAccessCommand(Guid Id, BreakGlassReviewOutcome Outcome, string? Note = null)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:break-glass:review";

    public string EntityName => "PharmacyBreakGlassAccess";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Break-glass access reviewed as {Outcome}";
}

public sealed class ReviewBreakGlassAccessCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<ReviewBreakGlassAccessCommand, Result>
{
    public async Task<Result> Handle(ReviewBreakGlassAccessCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var access = await dbContext.PharmacyBreakGlassAccesses
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (access is null)
            return Result.Failure(Error.NotFound("BreakGlass.NotFound", "The access record does not exist."));

        try
        {
            access.Review(request.Outcome, userId, clock.UtcNow, request.Note);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("BreakGlass.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("BreakGlass.AlreadyReviewed", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Integration diagnostics --------------------------------------------------------------------

public sealed record PharmacyInboxSourceDto(
    string Source,
    int Handled,
    DateTimeOffset? LastHandledAt,
    string? LastMessageType);

public sealed record PharmacyOutboxSummaryDto(
    Guid EventId,
    string EventType,
    string AggregateType,
    Guid AggregateId,
    string Status,
    int AttemptCount,
    DateTimeOffset OccurredAt,
    DateTimeOffset? LastAttemptAt,
    string? Error);

public sealed record PharmacyDiagnosticsDto(
    int OutboxPending,
    int OutboxFailed,
    int OutboxPublished,
    IReadOnlyList<PharmacyOutboxSummaryDto> RecentFailures,
    IReadOnlyList<PharmacyOutboxSummaryDto> Recent,
    /// <summary>What each inbound source has sent, and when it last did (spec §51).</summary>
    IReadOnlyList<PharmacyInboxSourceDto> Inbound);

/// <summary>
/// Whether pharmacy's messages are actually moving (spec §51), the same shape Inventory has.
///
/// Scoped to pharmacy's own event types rather than the whole outbox: a pharmacist looking at this
/// page wants to know whether their charges reached Billing, not how HR's payroll run is going.
/// </summary>
public sealed record PharmacyDiagnosticsQuery
    : IQuery<Result<PharmacyDiagnosticsDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:diagnostics:read";
}

public sealed class PharmacyDiagnosticsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<PharmacyDiagnosticsQuery, Result<PharmacyDiagnosticsDto>>
{
    /// <summary>Every pharmacy event type starts with this, which is what scopes the page.</summary>
    internal const string EventTypePrefix = "Pharmacy.";

    /// <summary>The sources pharmacy subscribes to, so a source that has gone quiet still has a row.</summary>
    internal static readonly string[] KnownInboundSources = ["emr", "hr", "workflow"];

    public async Task<Result<PharmacyDiagnosticsDto>> Handle(
        PharmacyDiagnosticsQuery request, CancellationToken cancellationToken)
    {
        var counts = await dbContext.OutboxMessages.AsNoTracking()
            .Where(m => m.EventType.StartsWith(EventTypePrefix))
            .GroupBy(m => m.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var recent = await dbContext.OutboxMessages.AsNoTracking()
            .Where(m => m.EventType.StartsWith(EventTypePrefix))
            .OrderByDescending(m => m.Id)
            .Take(50)
            .Select(m => new PharmacyOutboxSummaryDto(
                m.EventId, m.EventType, m.AggregateType, m.AggregateId,
                m.Status.ToString(), m.AttemptCount, m.OccurredAt, m.LastAttemptAt, m.Error))
            .ToListAsync(cancellationToken);

        var failed = await dbContext.OutboxMessages.AsNoTracking()
            .Where(m => m.EventType.StartsWith(EventTypePrefix) && m.Status == OutboxMessageStatus.Failed)
            .OrderByDescending(m => m.Id)
            .Take(50)
            .Select(m => new PharmacyOutboxSummaryDto(
                m.EventId, m.EventType, m.AggregateType, m.AggregateId,
                m.Status.ToString(), m.AttemptCount, m.OccurredAt, m.LastAttemptAt, m.Error))
            .ToListAsync(cancellationToken);

        var inboxRows = await dbContext.InboxMessages.AsNoTracking()
            .Where(m => KnownInboundSources.Contains(m.Source))
            .Select(m => new { m.Source, m.ProcessedAt, m.MessageType })
            .ToListAsync(cancellationToken);

        // In memory: SQLite cannot MAX a DateTimeOffset, and the row count here is small.
        var inbound = KnownInboundSources
            .Select(source =>
            {
                var forSource = inboxRows.Where(m => m.Source == source).ToList();
                var last = forSource.OrderByDescending(m => m.ProcessedAt).FirstOrDefault();

                return new PharmacyInboxSourceDto(source, forSource.Count, last?.ProcessedAt, last?.MessageType);
            })
            .ToList();

        return Result.Success(new PharmacyDiagnosticsDto(
            counts.FirstOrDefault(c => c.Status == OutboxMessageStatus.Pending)?.Count ?? 0,
            counts.FirstOrDefault(c => c.Status == OutboxMessageStatus.Failed)?.Count ?? 0,
            counts.FirstOrDefault(c => c.Status == OutboxMessageStatus.Published)?.Count ?? 0,
            failed,
            recent,
            inbound));
    }
}
