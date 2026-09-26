using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Authorization;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record PharmacyAuthorizationRequestDto(
    Guid Id,
    PharmacyAuthorizationKind Kind,
    PharmacyAuthorizationStatus Status,
    Guid? PharmacyOrderId,
    string? MedicationDisplay,
    Guid? MedicationConceptId,
    string? MedicationGenericName,
    Guid? PatientId,
    string? PatientName,
    Guid RequestedByUserId,
    string RequestedByName,
    DateTimeOffset RequestedAt,
    Guid? ClinicalRationaleItemId,
    string? ClinicalRationaleName,
    string? RationaleNote,
    FormularyStatus? RequestedFormularyStatus,
    int RequestVersion,
    Guid? WorkflowInstanceId,
    Guid? WorkflowTaskId,
    string? CorrelationId,
    /// <summary>Where the platform's task lives, for the deep link (spec §3.3, §4.2). Null until an instance exists.</summary>
    string? TaskDeepLink,
    DateTimeOffset? DecidedAt,
    string? DecisionReason,
    bool WasEmergencyOverride,
    DateTimeOffset? OverriddenAt,
    bool Authorizes);

// ---- Reader ----------------------------------------------------------------------------------

internal static class PharmacyAuthorizationReader
{
    /// <summary>
    /// Where a shared task lives. The platform owns the route; pharmacy only has to point at it,
    /// which is why this is a format string rather than a lookup into the platform's tables.
    /// </summary>
    internal const string TaskRouteFormat = "/workflow/tasks/{0}";

    internal static async Task<List<PharmacyAuthorizationRequestDto>> BuildAsync(
        IApplicationDbContext dbContext, IQueryable<PharmacyAuthorizationRequest> query, CancellationToken cancellationToken)
    {
        var rows = await query
            .Select(r => new
            {
                Request = r,
                MedicationDisplay = dbContext.PharmacyOrders.Where(o => o.Id == r.PharmacyOrderId)
                    .Select(o => o.MedicationDisplay).FirstOrDefault(),
                GenericName = dbContext.MedicationConcepts.Where(c => c.Id == r.MedicationConceptId)
                    .Select(c => c.GenericNameEn).FirstOrDefault(),
                PatientName = dbContext.Patients.Where(p => p.Id == r.PatientId)
                    .Select(p => p.Name.FirstName + " " + p.Name.LastName).FirstOrDefault(),
                RequestedByName = dbContext.AppUsers.Where(u => u.Id == r.RequestedByUserId)
                    .Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
                RationaleName = r.ClinicalRationaleItemId == null
                    ? null
                    : dbContext.ClinicalCatalogItems.Where(i => i.Id == r.ClinicalRationaleItemId).Select(i => i.NameEn).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => new PharmacyAuthorizationRequestDto(
                r.Request.Id,
                r.Request.Kind,
                r.Request.Status,
                r.Request.PharmacyOrderId,
                r.MedicationDisplay,
                r.Request.MedicationConceptId,
                r.GenericName,
                r.Request.PatientId,
                r.PatientName,
                r.Request.RequestedByUserId,
                r.RequestedByName ?? string.Empty,
                r.Request.RequestedAt,
                r.Request.ClinicalRationaleItemId,
                r.RationaleName,
                r.Request.RationaleNote,
                r.Request.RequestedFormularyStatus,
                r.Request.RequestVersion,
                r.Request.WorkflowInstanceId,
                r.Request.WorkflowTaskId,
                r.Request.CorrelationId,
                r.Request.WorkflowTaskId is { } taskId ? string.Format(TaskRouteFormat, taskId) : null,
                r.Request.DecidedAt,
                r.Request.DecisionReason,
                r.Request.WasEmergencyOverride,
                r.Request.OverriddenAt,
                r.Request.Authorizes))
            .ToList();
    }
}

// ---- The gate the rest of pharmacy asks ------------------------------------------------------

/// <summary>
/// Whether a restricted or non-formulary order has the authorization it needs (spec §6; HIS-085).
///
/// A static helper rather than an injected service on purpose: the verification handler already
/// holds the context, and giving it one more constructor dependency for a two-line question would
/// have rippled through every call site that builds it.
/// </summary>
public static class PharmacyAuthorizationGate
{
    /// <summary>
    /// The formulary position that needs somebody's authorization before this order is verified:
    /// an entry that says so outright, or one that is not on the formulary at all.
    /// </summary>
    public static async Task<bool> RequiresAuthorizationAsync(
        IApplicationDbContext dbContext, Guid? medicationConceptId, DateOnly today, CancellationToken cancellationToken)
    {
        if (medicationConceptId is not { } conceptId)
            return false;

        var entry = await dbContext.FormularyEntries.AsNoTracking()
            .Where(f => f.MedicationConceptId == conceptId
                        && f.EffectiveFrom <= today
                        && (f.EffectiveTo == null || f.EffectiveTo >= today))
            .OrderByDescending(f => f.Version)
            .Select(f => new { f.Status, f.RequiresApproval })
            .FirstOrDefaultAsync(cancellationToken);

        // No decision at all is not a restriction: most of the catalogue has no formulary row, and
        // treating silence as a block would stop the hospital rather than govern it.
        if (entry is null)
            return false;

        return entry.RequiresApproval
               || entry.Status is FormularyStatus.NonFormulary or FormularyStatus.Restricted;
    }

    /// <summary>Whether an approved (or emergency-overridden) request stands for this order.</summary>
    public static async Task<bool> IsAuthorizedAsync(
        IApplicationDbContext dbContext, Guid pharmacyOrderId, CancellationToken cancellationToken)
    {
        var requests = await dbContext.PharmacyAuthorizationRequests.AsNoTracking()
            .Where(r => r.PharmacyOrderId == pharmacyOrderId)
            .ToListAsync(cancellationToken);

        return requests.Any(r => r.Authorizes);
    }
}

// ---- Create ----------------------------------------------------------------------------------

/// <summary>
/// Raises a request somebody outside pharmacy has to decide (spec §3.3). The rationale is a coded
/// item plus a note: the code is what a formulary committee counts, the note is what this patient's
/// case needed.
/// </summary>
public sealed record CreatePharmacyAuthorizationRequestCommand(
    PharmacyAuthorizationKind Kind,
    Guid MedicationConceptId,
    Guid? PharmacyOrderId = null,
    Guid? ClinicalRationaleItemId = null,
    string? RationaleNote = null,
    FormularyStatus? RequestedFormularyStatus = null,
    bool SubmitImmediately = true) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    /// <summary>The coded reasons a medicine is requested outside the formulary's usual answer.</summary>
    public const string RationaleCatalog = "reason-non-formulary-request";

    public string PermissionCode => "pharmacy:authorizations:request";

    public string EntityName => "PharmacyAuthorizationRequest";

    public string? EntityId => PharmacyOrderId?.ToString();

    public string? Summary => $"{Kind} authorization requested";
}

public sealed class CreatePharmacyAuthorizationRequestCommandValidator : AbstractValidator<CreatePharmacyAuthorizationRequestCommand>
{
    public CreatePharmacyAuthorizationRequestCommandValidator()
    {
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.MedicationConceptId).NotEmpty();
        RuleFor(x => x.RationaleNote).MaximumLength(2000);
        RuleFor(x => x.PharmacyOrderId).NotEmpty()
            .When(x => x.Kind is not PharmacyAuthorizationKind.FormularyChange)
            .WithMessage("A patient-level request names the order it is about.");
        RuleFor(x => x.RequestedFormularyStatus).NotNull()
            .When(x => x.Kind is PharmacyAuthorizationKind.FormularyChange)
            .WithMessage("A formulary change says what the entry should become.");
    }
}

public sealed class CreatePharmacyAuthorizationRequestCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<CreatePharmacyAuthorizationRequestCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreatePharmacyAuthorizationRequestCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } requesterId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        if (!await dbContext.MedicationConcepts.AsNoTracking().AnyAsync(c => c.Id == request.MedicationConceptId, cancellationToken))
            return Result.Failure<Guid>(Error.NotFound("MedicationConcept.NotFound", "The requested medication does not exist."));

        Guid? patientId = null;
        Guid? encounterId = null;
        Guid? locationId = null;

        if (request.PharmacyOrderId is { } orderId)
        {
            var order = await dbContext.PharmacyOrders.AsNoTracking()
                .Where(o => o.Id == orderId && o.IsCurrentVersion)
                .Select(o => new { o.PatientId, o.EncounterId, o.PharmacyLocationId })
                .FirstOrDefaultAsync(cancellationToken);

            if (order is null)
            {
                return Result.Failure<Guid>(Error.NotFound(
                    "PharmacyOrder.NotFound", "The requested pharmacy order does not exist, or is not the current version."));
            }

            patientId = order.PatientId;
            encounterId = order.EncounterId;
            locationId = order.PharmacyLocationId;

            var open = await dbContext.PharmacyAuthorizationRequests.AsNoTracking()
                .Where(r => r.PharmacyOrderId == orderId && r.Kind == request.Kind)
                .ToListAsync(cancellationToken);

            if (open.Any(r => !r.IsDecided))
            {
                return Result.Failure<Guid>(Error.Conflict(
                    "PharmacyAuthorization.AlreadyOpen", "This order already has an open request of that kind."));
            }
        }

        if (request.ClinicalRationaleItemId is { } rationaleId
            && !await dbContext.ClinicalCatalogItems.AsNoTracking()
                .AnyAsync(
                    i => i.Id == rationaleId && i.IsActive
                         && dbContext.ClinicalCatalogs.Any(
                             c => c.Id == i.CatalogId && c.Code == CreatePharmacyAuthorizationRequestCommand.RationaleCatalog),
                    cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation(
                "PharmacyAuthorization.InvalidRationale", "Choose a rationale from the catalogue."));
        }

        PharmacyAuthorizationRequest authorization;

        try
        {
            authorization = PharmacyAuthorizationRequest.Create(
                request.Kind, requesterId, clock.UtcNow, request.PharmacyOrderId, request.MedicationConceptId,
                patientId, encounterId, locationId, request.ClinicalRationaleItemId, request.RationaleNote,
                request.RequestedFormularyStatus);

            if (request.SubmitImmediately)
                authorization.Submit(clock.UtcNow);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PharmacyAuthorization.Invalid", ex.Message));
        }

        dbContext.PharmacyAuthorizationRequests.Add(authorization);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(authorization.Id);
    }
}

// ---- Submit / resubmit -----------------------------------------------------------------------

public sealed record SubmitPharmacyAuthorizationRequestCommand(Guid RequestId)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:authorizations:request";

    public string EntityName => "PharmacyAuthorizationRequest";

    public string? EntityId => RequestId.ToString();
}

public sealed class SubmitPharmacyAuthorizationRequestCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<SubmitPharmacyAuthorizationRequestCommand, Result>
{
    public async Task<Result> Handle(SubmitPharmacyAuthorizationRequestCommand request, CancellationToken cancellationToken)
    {
        var authorization = await dbContext.PharmacyAuthorizationRequests
            .FirstOrDefaultAsync(r => r.Id == request.RequestId, cancellationToken);

        if (authorization is null)
            return Result.Failure(Error.NotFound("PharmacyAuthorization.NotFound", "The requested authorization does not exist."));

        try
        {
            authorization.Submit(clock.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("PharmacyAuthorization.NotSubmittable", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Emergency override ----------------------------------------------------------------------

/// <summary>
/// Sets a restriction aside now, with the review raised after the fact (spec §6). Its own permission
/// and a mandatory reason, because the whole value of an override policy is that the overrides are
/// countable afterwards.
/// </summary>
public sealed record RecordEmergencyOverrideCommand(
    Guid PharmacyOrderId,
    string Reason,
    Guid? ClinicalRationaleItemId = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:authorizations:emergency-override";

    public string EntityName => "PharmacyAuthorizationRequest";

    public string? EntityId => PharmacyOrderId.ToString();

    public string? Summary => "Emergency override of a medication restriction";
}

public sealed class RecordEmergencyOverrideCommandValidator : AbstractValidator<RecordEmergencyOverrideCommand>
{
    public RecordEmergencyOverrideCommandValidator()
    {
        RuleFor(x => x.PharmacyOrderId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
    }
}

public sealed class RecordEmergencyOverrideCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<RecordEmergencyOverrideCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordEmergencyOverrideCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var order = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => o.Id == request.PharmacyOrderId && o.IsCurrentVersion)
            .Select(o => new { o.Id, o.PatientId, o.EncounterId, o.PharmacyLocationId, o.MedicationConceptId })
            .FirstOrDefaultAsync(cancellationToken);

        if (order is null)
        {
            return Result.Failure<Guid>(Error.NotFound(
                "PharmacyOrder.NotFound", "The requested pharmacy order does not exist, or is not the current version."));
        }

        if (order.MedicationConceptId is null)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "PharmacyAuthorization.MedicationUnresolved", "Map this order to a catalog medication before overriding a restriction."));
        }

        var now = clock.UtcNow;

        var authorization = PharmacyAuthorizationRequest.Create(
            PharmacyAuthorizationKind.EmergencyOverride, userId, now, order.Id, order.MedicationConceptId,
            order.PatientId, order.EncounterId, order.PharmacyLocationId, request.ClinicalRationaleItemId, request.Reason);

        authorization.RecordEmergencyOverride(userId, now, request.Reason);

        // The override is taken now and reviewed afterwards: submitting it is what raises the
        // workflow, so the review is not something anybody has to remember to start.
        authorization.Submit(now);

        dbContext.PharmacyAuthorizationRequests.Add(authorization);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(authorization.Id);
    }
}

// ---- Return for more information ---------------------------------------------------------------

/// <summary>
/// Sends a submitted request back to the requester for more information (HIS-196).
///
/// <para>
/// <b>The outcome existed everywhere except here.</b> <c>PharmacyAuthorizationRequest.Return</c> was
/// written, <c>Submit</c> already accepts a <c>Returned</c> request and gives it a new
/// <c>RequestVersion</c>, and the open-requests query already lists <c>Returned</c> alongside
/// <c>Draft</c> and <c>Submitted</c> -- but nothing could produce the status, so the only way to ask a
/// prescriber a question was to <b>reject</b>. That is a different clinical meaning, and it does not take
/// the versioned resubmission path the entity was designed around.
/// </para>
///
/// <para>
/// <b>Its own permission, deliberately.</b> Returning is a reviewer's act, not the requester's, so it
/// cannot ride on <c>pharmacy:authorizations:request</c> -- that grant belongs to whoever raised the
/// request, and sharing it would let any requester return anybody's. It is not a denial either, so it
/// does not belong with a future approve/reject grant. This estate names a distinct code per high-trust
/// act (<c>pharmacy:cold-chain:decide</c>, <c>pharmacy:environment:decide</c>,
/// <c>billing:journal-entries:approve</c> beside <c>:write</c>), and a code that says exactly what it
/// permits cannot overstate later.
/// </para>
///
/// <para>
/// <b>A reason is required</b> -- a request sent back without saying what is missing asks the requester
/// to guess, which is the failure this outcome exists to prevent.
/// </para>
/// </summary>
public sealed record ReturnPharmacyAuthorizationRequestCommand(Guid RequestId, string Reason)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:authorizations:return";

    public string EntityName => "PharmacyAuthorizationRequest";

    public string? EntityId => RequestId.ToString();

    public string? Summary => "Authorization request returned for more information";
}

public sealed class ReturnPharmacyAuthorizationRequestCommandValidator : AbstractValidator<ReturnPharmacyAuthorizationRequestCommand>
{
    public ReturnPharmacyAuthorizationRequestCommandValidator()
    {
        RuleFor(x => x.RequestId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
    }
}

public sealed class ReturnPharmacyAuthorizationRequestCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<ReturnPharmacyAuthorizationRequestCommand, Result>
{
    public async Task<Result> Handle(ReturnPharmacyAuthorizationRequestCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var authorization = await dbContext.PharmacyAuthorizationRequests
            .FirstOrDefaultAsync(r => r.Id == request.RequestId, cancellationToken);

        if (authorization is null)
            return Result.Failure(Error.NotFound("PharmacyAuthorization.NotFound", "The requested authorization does not exist."));

        // A draft was never sent anywhere, so there is nothing to send back; the entity's own rule only
        // refuses a request that is already decided, which would let a draft through.
        if (authorization.Status is not (PharmacyAuthorizationStatus.Submitted or PharmacyAuthorizationStatus.PendingExternalApproval))
        {
            return Result.Failure(Error.Conflict(
                "PharmacyAuthorization.NotReturnable",
                $"A request in status '{authorization.Status}' cannot be returned for more information; only a submitted one can."));
        }

        try
        {
            // Return() nulls WorkflowInstanceId, WorkflowTaskId and WorkflowRequestVersion itself. That IS
            // the seam the other decisions use: a late outcome from the detached instance no longer
            // satisfies AcceptsOutcomeFor, so ApplyPharmacyAuthorizationOutcomeHandler logs it as stale and
            // ignores it instead of deciding a question that has since been rewritten. Nothing here has to
            // reach into the workflow to cancel anything.
            authorization.Return(clock.UtcNow, userId, request.Reason);
        }
        catch (ArgumentException ex)
        {
            // Requester is not reviewer (spec §47), enforced by the entity.
            return Result.Failure(Error.Validation("PharmacyAuthorization.RequesterCannotDecide", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("PharmacyAuthorization.NotReturnable", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Withdraw --------------------------------------------------------------------------------

/// <summary>
/// Withdraws a request the caller raised (HIS-209).
///
/// <para>
/// <b>Why this existed nowhere.</b> <c>PharmacyAuthorizationRequest.Cancel</c> was written and had zero
/// callers, so a request could never be taken back — while twenty-odd other entities in this codebase
/// (<c>Cheque</c>, <c>ClinicalOrder</c>, <c>Admission</c>, <c>Encounter</c>, <c>SurgeryCase</c> …) each
/// have a dedicated cancel command. This was the one member of a uniform convention missing its handler.
/// </para>
///
/// <para>
/// <b>Who may withdraw: the requester, and only the requester.</b> The pharmacy requirements name
/// <c>Cancelled</c> as a state (§2 state list) but say nothing about who may reach it, so the answer is
/// not available to read — and the narrow reading is the safe one. A reviewer who wants a request gone
/// already has <c>Reject</c>, which records a decision; letting a reviewer <i>withdraw</i> instead would
/// let a refusal be recorded as though the requester had thought better of it.
/// </para>
///
/// <para>
/// The permission is <c>pharmacy:authorizations:request</c> — the grant that lets somebody raise a
/// request in the first place. Taking your own request back is part of raising it, not a separate power,
/// so no new code was invented. Holding the grant is not enough on its own: the handler also checks that
/// the caller <i>is</i> the requester.
/// </para>
/// </summary>
public sealed record CancelPharmacyAuthorizationRequestCommand(Guid RequestId, string Reason)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:authorizations:request";

    public string EntityName => "PharmacyAuthorizationRequest";

    public string? EntityId => RequestId.ToString();

    public string? Summary => "Authorization request withdrawn by its requester";
}

public sealed class CancelPharmacyAuthorizationRequestCommandValidator : AbstractValidator<CancelPharmacyAuthorizationRequestCommand>
{
    public CancelPharmacyAuthorizationRequestCommandValidator()
    {
        RuleFor(x => x.RequestId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
    }
}

public sealed class CancelPharmacyAuthorizationRequestCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<CancelPharmacyAuthorizationRequestCommand, Result>
{
    public async Task<Result> Handle(CancelPharmacyAuthorizationRequestCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var authorization = await dbContext.PharmacyAuthorizationRequests
            .FirstOrDefaultAsync(r => r.Id == request.RequestId, cancellationToken);

        if (authorization is null)
            return Result.Failure(Error.NotFound("PharmacyAuthorization.NotFound", "The requested authorization does not exist."));

        // Requester-only, and checked here rather than in the entity: the entity records who withdrew a
        // request, and who is *allowed* to is an application policy that could reasonably differ by
        // deployment. A reviewer who wants this request gone rejects it, which records a decision.
        if (authorization.RequestedByUserId != userId)
        {
            return Result.Failure(Error.Forbidden(
                "PharmacyAuthorization.NotTheRequester",
                "Only the person who raised a request may withdraw it; a reviewer rejects it instead."));
        }

        try
        {
            authorization.Cancel(clock.UtcNow, userId, request.Reason);
        }
        catch (InvalidOperationException ex)
        {
            // The entity refuses an already-decided request rather than no-opping (HIS-209), so a caller
            // is told its withdrawal did not happen instead of being given a success that changed nothing.
            return Result.Failure(Error.Conflict("PharmacyAuthorization.NotWithdrawable", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Queries ---------------------------------------------------------------------------------

/// <summary>Requests raised by the current user, or against one order, newest first.</summary>
public sealed record PharmacyAuthorizationRequestsQuery(
    Guid? PharmacyOrderId = null,
    bool MineOnly = false,
    bool OpenOnly = false,
    int Limit = 100) : IQuery<Result<IReadOnlyList<PharmacyAuthorizationRequestDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:authorizations:read";
}

public sealed class PharmacyAuthorizationRequestsQueryValidator : AbstractValidator<PharmacyAuthorizationRequestsQuery>
{
    public PharmacyAuthorizationRequestsQueryValidator() => RuleFor(x => x.Limit).InclusiveBetween(1, 500);
}

public sealed class PharmacyAuthorizationRequestsQueryHandler(
    IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<PharmacyAuthorizationRequestsQuery, Result<IReadOnlyList<PharmacyAuthorizationRequestDto>>>
{
    public async Task<Result<IReadOnlyList<PharmacyAuthorizationRequestDto>>> Handle(
        PharmacyAuthorizationRequestsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PharmacyAuthorizationRequests.AsNoTracking();

        if (request.PharmacyOrderId is { } orderId)
            query = query.Where(r => r.PharmacyOrderId == orderId);

        if (request.MineOnly && currentUser.UserId is { } userId)
            query = query.Where(r => r.RequestedByUserId == userId);

        if (request.OpenOnly)
        {
            query = query.Where(r => r.Status == PharmacyAuthorizationStatus.Draft
                                     || r.Status == PharmacyAuthorizationStatus.Submitted
                                     || r.Status == PharmacyAuthorizationStatus.PendingExternalApproval
                                     || r.Status == PharmacyAuthorizationStatus.Returned);
        }

        // Ordered by the id, which is a v7 GUID: newest first without asking SQLite to sort a
        // DateTimeOffset, which it cannot do.
        var rows = await PharmacyAuthorizationReader.BuildAsync(
            dbContext, query.OrderByDescending(r => r.Id).Take(request.Limit), cancellationToken);

        return Result.Success<IReadOnlyList<PharmacyAuthorizationRequestDto>>(rows);
    }
}
