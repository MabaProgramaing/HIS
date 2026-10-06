using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Domain.Entities.Workflow;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Notifications;

// ---- Categories ------------------------------------------------------------------------------

/// <summary>
/// Every category a notification can carry (HIS-066): the workflow engine's five plus the module
/// alerts (HIS-041/057) and "system". The bell groups by these, and preferences are per category.
/// </summary>
public static class NotificationCategories
{
    public const string InventoryAlert = "inventory-alert";
    public const string PharmacyAlert = "pharmacy-alert";
    public const string System = "system";

    public static readonly IReadOnlyList<string> All =
    [
        InventoryAlert,
        PharmacyAlert,
        WorkflowNotificationCategories.TaskAssigned,
        WorkflowNotificationCategories.WorkflowOutcome,
        WorkflowNotificationCategories.WorkflowStep,
        WorkflowNotificationCategories.SlaReminder,
        WorkflowNotificationCategories.Escalation,
        System,
    ];

    /// <summary>Escalations are operationally mandatory on every channel (spec §35).</summary>
    public static bool IsLocked(string category) => category == WorkflowNotificationCategories.Escalation;

    public static bool IsKnown(string category) => All.Contains(category);
}

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record NotificationDto(
    Guid Id,
    string Title,
    string Body,
    string Category,
    string? DeepLink,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReadAt,
    string? TitleKey = null,
    string? BodyKey = null,
    string? MessageParams = null);

public sealed record NotificationCategoryCountDto(string Category, int Unread);

/// <summary>What the bell needs on every poll: the badge and the per-category split, in one cheap read.</summary>
public sealed record NotificationBadgeDto(int Unread, IReadOnlyList<NotificationCategoryCountDto> ByCategory);

public sealed record NotificationPreferenceDto(string Category, bool InAppEnabled, bool EmailEnabled, bool Locked);

public sealed record NotificationPreferenceInput(string Category, bool InAppEnabled, bool EmailEnabled);

// ---- Preference policy -----------------------------------------------------------------------

/// <summary>
/// The one place a producer asks "does this person want this category in their inbox". An absent
/// row means yes; a locked category is always yes. The alert handlers (HIS-041/057) call this before
/// writing, so an opted-out category never reaches the inbox rather than arriving muted.
/// </summary>
public static class NotificationPreferencePolicy
{
    public static async Task<List<Guid>> FilterRecipientsAsync(
        IApplicationDbContext dbContext, IReadOnlyList<Guid> recipientIds, string category, CancellationToken cancellationToken)
    {
        if (recipientIds.Count == 0 || NotificationCategories.IsLocked(category))
            return recipientIds.ToList();

        var optedOut = await dbContext.WorkflowNotificationPreferences.AsNoTracking()
            .Where(p => p.Category == category && !p.InAppEnabled && recipientIds.Contains(p.UserId))
            .Select(p => p.UserId)
            .ToListAsync(cancellationToken);

        return optedOut.Count == 0 ? recipientIds.ToList() : recipientIds.Where(id => !optedOut.Contains(id)).ToList();
    }
}

// ---- Inbox -----------------------------------------------------------------------------------

/// <summary>
/// The caller's inbox (HIS-066), newest first, optionally one category or unread only. No permission
/// beyond being signed in: it is one's own inbox, and every module's shell shows it.
/// </summary>
public sealed record ListMyNotificationsQuery(
    string? Category = null,
    bool UnreadOnly = false,
    int PageNumber = 1,
    int PageSize = 25) : IQuery<Result<PagedResult<NotificationDto>>>, ISelfScopedRequest;

public sealed class ListMyNotificationsQueryValidator : AbstractValidator<ListMyNotificationsQuery>
{
    public ListMyNotificationsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Category).MaximumLength(64);
    }
}

public sealed class ListMyNotificationsQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<ListMyNotificationsQuery, Result<PagedResult<NotificationDto>>>
{
    public async Task<Result<PagedResult<NotificationDto>>> Handle(ListMyNotificationsQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<PagedResult<NotificationDto>>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var query = dbContext.WorkflowNotifications.AsNoTracking().Where(n => n.RecipientId == userId);

        if (!string.IsNullOrWhiteSpace(request.Category))
        {
            var category = request.Category.Trim().ToLowerInvariant();
            query = query.Where(n => n.Category == category);
        }

        if (request.UnreadOnly)
            query = query.Where(n => n.ReadAt == null);

        var total = await query.CountAsync(cancellationToken);

        var items = await query
            // "Newest first" means by the time it was created (HIS-147).
            //
            // It used to order by Id. Ids are v7 and so time-ordered, but only to the MILLISECOND and
            // random below it, so notifications written inside one millisecond -- one event fanning
            // out, any batch the outbox dispatches together -- sorted by the random tail of their ids,
            // in no meaningful order, in a list that promises newest first.
            //
            // The comment that stood here described that accurately and still ordered by Id, because
            // SQLite (the provider the tests run on) rejects a DateTimeOffset ORDER BY outright. That
            // is true, and it is a fact about the test provider rather than about what the inbox owes
            // a user: bending the production query to suit SQLite is what produced the defect. So the
            // query is now correct for the database this ships on, and its ordering is asserted
            // against PostgreSQL in NotificationCentreInboxOrderingTests.
            .OrderByDescending(n => n.CreatedAt)
            // Id as the tie-break, so rows sharing a CreatedAt have ONE defined order rather than
            // whichever the provider happens to return. Below a millisecond nothing is meaningfully
            // "newer"; what a paged list needs is determinism, so a row cannot appear on two pages or
            // on neither.
            .ThenByDescending(n => n.Id)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(n => new NotificationDto(
                n.Id, n.Title, n.Body, n.Category, n.DeepLink, n.CreatedAt, n.ReadAt, n.TitleKey, n.BodyKey, n.MessageParams))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<NotificationDto>(items, total, request.PageNumber, request.PageSize));
    }
}

/// <summary>The badge: unread total and the split by category, grouped in SQL, for the 60-second poll.</summary>
public sealed record GetMyNotificationBadgeQuery : IQuery<Result<NotificationBadgeDto>>, ISelfScopedRequest;

public sealed class GetMyNotificationBadgeQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<GetMyNotificationBadgeQuery, Result<NotificationBadgeDto>>
{
    public async Task<Result<NotificationBadgeDto>> Handle(GetMyNotificationBadgeQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<NotificationBadgeDto>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var counts = await dbContext.WorkflowNotifications.AsNoTracking()
            .Where(n => n.RecipientId == userId && n.ReadAt == null)
            .GroupBy(n => n.Category)
            .Select(g => new NotificationCategoryCountDto(g.Key, g.Count()))
            .ToListAsync(cancellationToken);

        return Result.Success(new NotificationBadgeDto(counts.Sum(c => c.Unread), counts.OrderByDescending(c => c.Unread).ToList()));
    }
}

// ---- Mark read -------------------------------------------------------------------------------

public sealed record MarkNotificationReadCommand(Guid Id) : ICommand<Result>, ISelfScopedRequest;

public sealed class MarkNotificationReadCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<MarkNotificationReadCommand, Result>
{
    public async Task<Result> Handle(MarkNotificationReadCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        // Someone else's notification is "not found", not "forbidden": the id itself says nothing.
        var notification = await dbContext.WorkflowNotifications
            .FirstOrDefaultAsync(n => n.Id == request.Id && n.RecipientId == userId, cancellationToken);

        if (notification is null)
            return Result.Failure(Error.NotFound("Notification.NotFound", "The notification does not exist."));

        notification.MarkRead(clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

/// <summary>Everything unread, or everything unread in one category, read at once.</summary>
public sealed record MarkAllNotificationsReadCommand(string? Category = null) : ICommand<Result<int>>, ISelfScopedRequest;

public sealed class MarkAllNotificationsReadCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<MarkAllNotificationsReadCommand, Result<int>>
{
    public async Task<Result<int>> Handle(MarkAllNotificationsReadCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<int>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var query = dbContext.WorkflowNotifications.Where(n => n.RecipientId == userId && n.ReadAt == null);

        if (!string.IsNullOrWhiteSpace(request.Category))
        {
            var category = request.Category.Trim().ToLowerInvariant();
            query = query.Where(n => n.Category == category);
        }

        var unread = await query.ToListAsync(cancellationToken);
        var now = clock.UtcNow;
        foreach (var notification in unread)
            notification.MarkRead(now);

        if (unread.Count > 0)
            await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(unread.Count);
    }
}

// ---- Preferences -----------------------------------------------------------------------------

/// <summary>Every category with its switches -- a row the user never touched reads as on/on.</summary>
public sealed record GetMyNotificationPreferencesQuery : IQuery<Result<IReadOnlyList<NotificationPreferenceDto>>>, ISelfScopedRequest;

public sealed class GetMyNotificationPreferencesQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<GetMyNotificationPreferencesQuery, Result<IReadOnlyList<NotificationPreferenceDto>>>
{
    public async Task<Result<IReadOnlyList<NotificationPreferenceDto>>> Handle(GetMyNotificationPreferencesQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<IReadOnlyList<NotificationPreferenceDto>>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var stored = await dbContext.WorkflowNotificationPreferences.AsNoTracking()
            .Where(p => p.UserId == userId)
            .ToDictionaryAsync(p => p.Category, cancellationToken);

        var preferences = NotificationCategories.All.Select(category =>
        {
            var locked = NotificationCategories.IsLocked(category);
            var row = stored.GetValueOrDefault(category);
            return new NotificationPreferenceDto(
                category,
                locked || (row?.InAppEnabled ?? true),
                locked || (row?.EmailEnabled ?? true),
                locked);
        }).ToList();

        return Result.Success<IReadOnlyList<NotificationPreferenceDto>>(preferences);
    }
}

/// <summary>The whole matrix in one write, so the settings page saves once rather than per switch.</summary>
public sealed record SetMyNotificationPreferencesCommand(IReadOnlyList<NotificationPreferenceInput> Preferences)
    : ICommand<Result<IReadOnlyList<NotificationPreferenceDto>>>, ISelfScopedRequest;

public sealed class SetMyNotificationPreferencesCommandValidator : AbstractValidator<SetMyNotificationPreferencesCommand>
{
    public SetMyNotificationPreferencesCommandValidator()
    {
        RuleFor(x => x.Preferences).NotNull();
        RuleForEach(x => x.Preferences).ChildRules(p =>
        {
            p.RuleFor(x => x.Category).NotEmpty().MaximumLength(64)
                .Must(c => NotificationCategories.IsKnown(c.Trim().ToLowerInvariant()))
                .WithMessage(x => $"'{x.Category}' is not a known notification category.");
        });
    }
}

public sealed class SetMyNotificationPreferencesCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, ISender sender)
    : IRequestHandler<SetMyNotificationPreferencesCommand, Result<IReadOnlyList<NotificationPreferenceDto>>>
{
    public async Task<Result<IReadOnlyList<NotificationPreferenceDto>>> Handle(SetMyNotificationPreferencesCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<IReadOnlyList<NotificationPreferenceDto>>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        foreach (var input in request.Preferences)
        {
            var category = input.Category.Trim().ToLowerInvariant();

            if (NotificationCategories.IsLocked(category) && (!input.InAppEnabled || !input.EmailEnabled))
            {
                return Result.Failure<IReadOnlyList<NotificationPreferenceDto>>(Error.Conflict(
                    "NotificationPreference.Locked", "Escalation notifications cannot be disabled."));
            }
        }

        var existing = await dbContext.WorkflowNotificationPreferences
            .Where(p => p.UserId == userId)
            .ToDictionaryAsync(p => p.Category, cancellationToken);

        foreach (var input in request.Preferences)
        {
            var category = input.Category.Trim().ToLowerInvariant();

            if (existing.TryGetValue(category, out var row))
            {
                row.SetInAppEnabled(input.InAppEnabled);
                row.SetEmailEnabled(input.EmailEnabled);
            }
            else
            {
                var created = WorkflowNotificationPreference.Create(userId, category, input.EmailEnabled);
                created.SetInAppEnabled(input.InAppEnabled);
                await unitOfWork.Repository<WorkflowNotificationPreference>().AddAsync(created, cancellationToken);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await sender.Send(new GetMyNotificationPreferencesQuery(), cancellationToken);
    }
}
