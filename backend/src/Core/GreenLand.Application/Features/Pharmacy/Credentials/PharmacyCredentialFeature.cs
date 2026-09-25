using FluentValidation;
using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Credentials;

// ---- Credential gating (spec §42; HIS-098) -------------------------------------------------------
//
// Permissions said who may verify and dispense; nothing said whether that person still held a
// licence. HR has known all along — Credential, its category and its verification status — and
// pharmacy never asked.
//
// This asks, at the moment of the act rather than at login, and it is effective-dated: an expiry
// notice that arrives three days late bites on the expiry, not on the day it was processed. The
// alternative quietly blesses three days of work nobody was licensed for.
//
// NOTE ON SCOPE (HIS-098): the task's other half — payer authorization status on the order — is NOT
// built, and deliberately. There is no patient coverage, payer, claim or prior-authorization model
// anywhere in this codebase; Billing is a general ledger, and the only Insurance* entities are HR's
// EMPLOYEE benefits. Showing those on a patient's order would be both wrong and a privacy breach,
// and a status badge the system cannot actually know is worse than no badge at all.

/// <summary>What stands between one pharmacist and the act they are trying to perform.</summary>
public sealed record PharmacyCredentialStatusDto(
    Guid AppUserId,
    string UserName,
    Guid? EmployeeId,
    Guid? CredentialId,
    string? CredentialNumber,
    string? IssuingAuthority,
    DateOnly? ExpiryDate,
    CredentialVerificationStatus? CredentialStatus,
    bool IsExpiringSoon,
    bool IsBlocked,
    PharmacySuspensionReason? BlockingReason,
    /// <summary>The suspension row, where a suspension is what blocks. A bad licence is fixed in HR.</summary>
    Guid? SuspensionId,
    DateOnly? SuspendedFrom,
    string? SuspensionNote);

/// <summary>
/// Whether a person may do pharmacy work today (spec §42).
///
/// A static gate, like the module's other policy checks: the verify and dispense pipelines already
/// take a long list of collaborators, and every test call site that would change is a test that is
/// not about credentials.
/// </summary>
public static class PharmacyCredentialGate
{
    /// <summary>
    /// The block, or null when there is none. Two independent things can block: a suspension row
    /// that is in force today, and the licence itself.
    /// </summary>
    public static async Task<Error?> CheckAsync(
        IApplicationDbContext dbContext, Guid appUserId, DateOnly on, CancellationToken cancellationToken)
    {
        var suspension = await dbContext.PharmacyPermissionSuspensions.AsNoTracking()
            .Where(s => s.AppUserId == appUserId && s.LiftedAt == null && s.EffectiveFrom <= on)
            .OrderBy(s => s.EffectiveFrom)
            .Select(s => new { s.Reason, s.EffectiveFrom, s.Note })
            .FirstOrDefaultAsync(cancellationToken);

        if (suspension is not null)
        {
            return Error.Forbidden(
                "Pharmacy.CredentialSuspended",
                suspension.Reason is PharmacySuspensionReason.EmploymentEnded
                    ? "This account's pharmacy permissions were withdrawn when employment ended."
                    : $"This account is suspended from pharmacy work from {suspension.EffectiveFrom:yyyy-MM-dd}"
                      + (suspension.Note is null ? "." : $": {suspension.Note}"));
        }

        var employeeId = await dbContext.Employees.AsNoTracking()
            .Where(e => e.AppUserId == appUserId)
            .Select(e => (Guid?)e.Id)
            .FirstOrDefaultAsync(cancellationToken);

        // A user with no HR employee record is not blocked. Pharmacy does not own the employment
        // register, and refusing everybody HR has not linked yet would stop the pharmacy working on
        // the morning this deploys — the block is for a licence that is known to be bad.
        if (employeeId is not { } employee)
            return null;

        var licence = await dbContext.Credentials.AsNoTracking()
            .Where(c => c.EmployeeId == employee
                        && c.Category == PharmacyCredentialRules.GatingCategory
                        && c.IsCurrentVersion)
            .Select(c => new { c.Id, c.Status, c.ExpiryDate })
            .FirstOrDefaultAsync(cancellationToken);

        // Likewise no licence on file: HR has not recorded one, which is an HR gap and not a reason
        // for pharmacy to refuse an act. The credentials board shows it so somebody can fix it.
        if (licence is null)
            return null;

        if (PharmacyCredentialRules.LicencePermits(licence.Status, licence.ExpiryDate, on))
            return null;

        var reason = PharmacyCredentialRules.BlockingReason(licence.Status, licence.ExpiryDate, on);

        return Error.Forbidden(
            "Pharmacy.CredentialInvalid",
            reason is PharmacySuspensionReason.CredentialWithdrawn
                ? "This pharmacist's professional licence is suspended or revoked."
                : "This pharmacist's professional licence has expired or is not verified.");
    }
}

// ---- The board ------------------------------------------------------------------------------------

/// <summary>Who is gated and why (spec §42), plus the licences about to run out.</summary>
public sealed record PharmacyCredentialBoardQuery(bool BlockedOnly = false)
    : IQuery<Result<IReadOnlyList<PharmacyCredentialStatusDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:credentials:read";
}

public sealed class PharmacyCredentialBoardQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<PharmacyCredentialBoardQuery, Result<IReadOnlyList<PharmacyCredentialStatusDto>>>
{
    public async Task<Result<IReadOnlyList<PharmacyCredentialStatusDto>>> Handle(
        PharmacyCredentialBoardQuery request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        // Everyone who may verify: the board is about the people who can act, not about everybody
        // HR employs. Filtered in memory over the loaded roles, because the permission union is a
        // property on the aggregate rather than a queryable join.
        var users = (await dbContext.AppUsers.AsNoTracking()
                .Include(u => u.Roles).ThenInclude(r => r.Permissions)
                .Where(u => u.IsActive)
                .ToListAsync(cancellationToken))
            .Where(u => u.EffectivePermissionCodes.Contains("pharmacy:verification:perform"))
            .Select(u => new { u.Id, Name = u.Name.FirstName + " " + u.Name.LastName })
            .ToList();

        if (users.Count == 0)
            return Result.Success<IReadOnlyList<PharmacyCredentialStatusDto>>([]);

        var pharmacyUserIds = users.Select(u => u.Id).ToList();

        var employees = await dbContext.Employees.AsNoTracking()
            .Where(e => e.AppUserId != null && pharmacyUserIds.Contains(e.AppUserId.Value))
            .Select(e => new { e.Id, AppUserId = e.AppUserId!.Value })
            .ToListAsync(cancellationToken);

        var employeeIds = employees.Select(e => e.Id).ToList();

        var licences = await dbContext.Credentials.AsNoTracking()
            .Where(c => employeeIds.Contains(c.EmployeeId)
                        && c.Category == PharmacyCredentialRules.GatingCategory
                        && c.IsCurrentVersion)
            .Select(c => new { c.Id, c.EmployeeId, c.CredentialNumber, c.IssuingAuthority, c.ExpiryDate, c.Status })
            .ToListAsync(cancellationToken);

        var suspensions = await dbContext.PharmacyPermissionSuspensions.AsNoTracking()
            .Where(s => s.LiftedAt == null && pharmacyUserIds.Contains(s.AppUserId))
            .Select(s => new { s.Id, s.AppUserId, s.Reason, s.EffectiveFrom, s.Note })
            .ToListAsync(cancellationToken);

        var rows = users.Select(user =>
        {
            var employee = employees.FirstOrDefault(e => e.AppUserId == user.Id);
            var licence = employee is null ? null : licences.FirstOrDefault(l => l.EmployeeId == employee.Id);

            var suspension = suspensions
                .Where(s => s.AppUserId == user.Id && s.EffectiveFrom <= today)
                .OrderBy(s => s.EffectiveFrom)
                .FirstOrDefault();

            var licenceBlocks = licence is not null
                && !PharmacyCredentialRules.LicencePermits(licence.Status, licence.ExpiryDate, today);

            return new PharmacyCredentialStatusDto(
                user.Id,
                user.Name,
                employee?.Id,
                licence?.Id,
                licence?.CredentialNumber,
                licence?.IssuingAuthority,
                licence?.ExpiryDate,
                licence?.Status,
                licence is not null && PharmacyCredentialRules.IsExpiring(licence.ExpiryDate, today),
                suspension is not null || licenceBlocks,
                suspension?.Reason
                    ?? (licenceBlocks
                        ? PharmacyCredentialRules.BlockingReason(licence!.Status, licence.ExpiryDate, today)
                        : null),
                suspension?.Id,
                suspension?.EffectiveFrom,
                suspension?.Note);
        }).ToList();

        if (request.BlockedOnly)
            rows = rows.Where(r => r.IsBlocked).ToList();

        // Blocked first, then the ones about to be: the board is read to find who cannot work today
        // and who will not be able to next month.
        return Result.Success<IReadOnlyList<PharmacyCredentialStatusDto>>(
            rows.OrderByDescending(r => r.IsBlocked)
                .ThenByDescending(r => r.IsExpiringSoon)
                .ThenBy(r => r.UserName)
                .ToList());
    }
}

// ---- Listening to HR ------------------------------------------------------------------------------

/// <summary>
/// Withdraws pharmacy work from somebody whose licence has expired (spec §42), effective on the
/// expiry date rather than on the day the message arrived.
/// </summary>
public sealed class CredentialExpiredPharmacyHandler(
    IApplicationDbContext dbContext, IInboxGuard inbox, IDateTimeProvider clock)
    : INotificationHandler<DomainEventNotification<CredentialExpiredDomainEvent>>
{
    internal const string InboxSource = "hr";

    // The catalogue supplies the word rather than a copy of it. This label is written to
    // InboxMessages.MessageType and shown on the pharmacy governance screen next to the
    // OutboxMessages.EventType that HR writes for the same event, so the two halves of one story
    // read the same even if the vocabulary changes. Note what this is NOT: the subscription is by
    // domain-event type in the interface above, so renaming the constant is a compile error here
    // and could never have silently unsubscribed pharmacy from anything.
    internal const string InboxMessageType = IntegrationEventTypes.CredentialExpired;

    public async Task Handle(
        DomainEventNotification<CredentialExpiredDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        var messageId = e.CredentialId.ToString("N");

        if (await inbox.AlreadyProcessedAsync(messageId, InboxSource, cancellationToken))
            return;

        var category = await dbContext.Credentials.AsNoTracking()
            .Where(c => c.Id == e.CredentialId)
            .Select(c => (CredentialCategory?)c.Category)
            .FirstOrDefaultAsync(cancellationToken);

        var appUserId = await dbContext.Employees.AsNoTracking()
            .Where(emp => emp.Id == e.EmployeeId)
            .Select(emp => emp.AppUserId)
            .FirstOrDefaultAsync(cancellationToken);

        // Only the licence gates pharmacy work, and only for somebody with an account to gate.
        if (category == PharmacyCredentialRules.GatingCategory && appUserId is { } userId)
        {
            var already = await dbContext.PharmacyPermissionSuspensions
                .AnyAsync(s => s.CredentialId == e.CredentialId && s.LiftedAt == null, cancellationToken);

            if (!already)
            {
                dbContext.PharmacyPermissionSuspensions.Add(PharmacyPermissionSuspension.Raise(
                    userId,
                    PharmacySuspensionReason.CredentialExpired,
                    e.ExpiryDate ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime),
                    e.CredentialId,
                    e.EmployeeId,
                    "Professional licence expired."));
            }
        }

        await inbox.MarkProcessedAsync(messageId, InboxSource, InboxMessageType, null, cancellationToken);
    }
}

/// <summary>
/// Withdraws pharmacy work when employment ends (spec §42).
///
/// Effective today rather than on a termination date, because the employment record does not carry
/// one — and erring towards "from now" is the safe direction for a permission to be removed. Said
/// here rather than inferred, so the difference from the credential path is on the record.
/// </summary>
public sealed class EmployeeTerminatedPharmacyHandler(
    IApplicationDbContext dbContext, IInboxGuard inbox, IDateTimeProvider clock)
    : INotificationHandler<DomainEventNotification<EmployeeTerminatedDomainEvent>>
{
    internal const string InboxSource = "hr";

    // The catalogue supplies the word, for the reason given on the handler above.
    internal const string InboxMessageType = IntegrationEventTypes.EmployeeTerminated;

    public async Task Handle(
        DomainEventNotification<EmployeeTerminatedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        var messageId = e.EmployeeId.ToString("N");

        if (await inbox.AlreadyProcessedAsync(messageId, InboxSource, cancellationToken))
            return;

        var appUserId = await dbContext.Employees.AsNoTracking()
            .Where(emp => emp.Id == e.EmployeeId)
            .Select(emp => emp.AppUserId)
            .FirstOrDefaultAsync(cancellationToken);

        if (appUserId is { } userId)
        {
            var already = await dbContext.PharmacyPermissionSuspensions
                .AnyAsync(
                    s => s.EmployeeId == e.EmployeeId
                         && s.Reason == PharmacySuspensionReason.EmploymentEnded
                         && s.LiftedAt == null,
                    cancellationToken);

            if (!already)
            {
                dbContext.PharmacyPermissionSuspensions.Add(PharmacyPermissionSuspension.Raise(
                    userId,
                    PharmacySuspensionReason.EmploymentEnded,
                    DateOnly.FromDateTime(clock.UtcNow.UtcDateTime),
                    null,
                    e.EmployeeId,
                    "Employment ended."));
            }
        }

        await inbox.MarkProcessedAsync(messageId, InboxSource, InboxMessageType, null, cancellationToken);
    }
}

// ---- Lifting it -------------------------------------------------------------------------------------

/// <summary>A renewed licence, a rehire. The reason is required (spec §42).</summary>
public sealed record LiftPharmacySuspensionCommand(Guid Id, string Reason)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:credentials:govern";

    public string EntityName => "PharmacyPermissionSuspension";

    public string? EntityId => Id.ToString();

    public string? Summary => "Pharmacy suspension lifted";
}

public sealed class LiftPharmacySuspensionCommandValidator : AbstractValidator<LiftPharmacySuspensionCommand>
{
    public LiftPharmacySuspensionCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
    }
}

public sealed class LiftPharmacySuspensionCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<LiftPharmacySuspensionCommand, Result>
{
    public async Task<Result> Handle(LiftPharmacySuspensionCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var suspension = await dbContext.PharmacyPermissionSuspensions
            .FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken);

        if (suspension is null)
            return Result.Failure(Error.NotFound("Pharmacy.SuspensionNotFound", "The suspension does not exist."));

        try
        {
            suspension.Lift(userId, clock.UtcNow, request.Reason);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("Pharmacy.SuspensionInvalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Pharmacy.SuspensionAlreadyLifted", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

/// <summary>Suspends somebody by hand, with the reason (spec §42).</summary>
public sealed record SuspendPharmacyUserCommand(Guid AppUserId, string Reason, DateOnly? EffectiveFrom = null)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:credentials:govern";

    public string EntityName => "PharmacyPermissionSuspension";

    public string? EntityId => AppUserId.ToString();

    public string? Summary => "Pharmacy suspension raised";
}

public sealed class SuspendPharmacyUserCommandValidator : AbstractValidator<SuspendPharmacyUserCommand>
{
    public SuspendPharmacyUserCommandValidator()
    {
        RuleFor(x => x.AppUserId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
    }
}

public sealed class SuspendPharmacyUserCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<SuspendPharmacyUserCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SuspendPharmacyUserCommand request, CancellationToken cancellationToken)
    {
        if (!await dbContext.AppUsers.AsNoTracking().AnyAsync(u => u.Id == request.AppUserId, cancellationToken))
            return Result.Failure<Guid>(Error.NotFound("User.NotFound", "The user does not exist."));

        PharmacyPermissionSuspension suspension;

        try
        {
            suspension = PharmacyPermissionSuspension.Raise(
                request.AppUserId,
                PharmacySuspensionReason.Manual,
                request.EffectiveFrom ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime),
                note: request.Reason);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Pharmacy.SuspensionInvalid", ex.Message));
        }

        dbContext.PharmacyPermissionSuspensions.Add(suspension);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(suspension.Id);
    }
}
