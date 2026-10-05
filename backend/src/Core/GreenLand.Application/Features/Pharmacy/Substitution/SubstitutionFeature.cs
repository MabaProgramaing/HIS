using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Substitution;

// ---- Substitution rules and prescriber acknowledgement (spec §40; HIS-097) -----------------------
//
// Before this, "may a pharmacist give something else?" was one boolean on each alternative
// relationship, and "the prescriber agreed" was a user id typed into the dispense request — which
// meant whoever held the pharmacist's permission could satisfy it with their own id.
//
// Now the hospital writes rules (per facility, per kind of substitution, scoped as narrowly as it
// likes), and an acknowledgement is a row somebody actually answered.

/// <summary>What the hospital says about one proposed swap, and why.</summary>
public sealed record SubstitutionDecisionDto(
    SubstitutionDecision Decision,
    Guid? RuleId,
    SubstitutionRuleScope? Scope,
    bool FromFacilityRule,
    /// <summary>True when no rule covers it and the alternative relationship's own flag decided.</summary>
    bool FromBuiltInDefault);

/// <summary>
/// Resolves what the hospital allows for a substitution (spec §40).
///
/// A static gate rather than an injected service, following the pattern the module already uses for
/// its other policy checks: the dispense pipeline's constructor is long enough, and every test call
/// site that would have to change is a test that is not about substitution.
/// </summary>
public static class SubstitutionGate
{
    public static async Task<SubstitutionDecisionDto> ResolveAsync(
        IApplicationDbContext dbContext,
        Guid orderedConceptId,
        Guid proposedConceptId,
        MedicationAlternativeType alternativeType,
        bool alternativeRequiresApproval,
        Guid? facilityId,
        DateOnly on,
        CancellationToken cancellationToken)
    {
        // Rules are few and read on every substitution; loading the live ones beats four queries.
        var rules = await dbContext.SubstitutionRules.AsNoTracking()
            .Where(r => r.IsActive && (r.FacilityId == null || r.FacilityId == facilityId))
            .ToListAsync(cancellationToken);

        var concept = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => c.Id == proposedConceptId)
            .Select(c => new { c.TherapeuticClassItemId })
            .FirstOrDefaultAsync(cancellationToken);

        // The interchange group lives on the product, so the concept's group is whichever its
        // products carry -- a concept whose products disagree is a data question, not a policy one.
        var groupId = await dbContext.MedicationProducts.AsNoTracking()
            .Where(p => p.IsActive && p.MedicationConceptId == proposedConceptId && p.SubstitutionGroupId != null)
            .Select(p => p.SubstitutionGroupId)
            .FirstOrDefaultAsync(cancellationToken);

        var rule = SubstitutionPolicy.Resolve(
            rules, alternativeType, orderedConceptId, groupId, concept?.TherapeuticClassItemId, facilityId, on);

        return new SubstitutionDecisionDto(
            SubstitutionPolicy.DecisionFor(rule, alternativeRequiresApproval),
            rule?.Id,
            rule?.Scope,
            rule?.FacilityId is not null,
            rule is null);
    }

    /// <summary>
    /// Whether the prescriber has agreed to this swap on this order. Looked up rather than trusted:
    /// the point of the record is that somebody other than the pharmacist answered.
    /// </summary>
    public static Task<bool> IsAcknowledgedAsync(
        IApplicationDbContext dbContext,
        Guid pharmacyOrderId,
        Guid orderedConceptId,
        Guid proposedConceptId,
        CancellationToken cancellationToken) =>
        dbContext.SubstitutionAcknowledgements.AsNoTracking()
            .AnyAsync(
                a => a.PharmacyOrderId == pharmacyOrderId
                     && a.OrderedConceptId == orderedConceptId
                     && a.ProposedConceptId == proposedConceptId
                     && a.Status == SubstitutionAcknowledgementStatus.Acknowledged,
                cancellationToken);
}

// ---- Rules ---------------------------------------------------------------------------------------

public sealed record SubstitutionRuleDto(
    Guid Id,
    Guid? FacilityId,
    MedicationAlternativeType? AlternativeType,
    SubstitutionRuleScope Scope,
    Guid? ScopeEntityId,
    string? ScopeName,
    SubstitutionDecision Decision,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    Guid? ApprovedByUserId,
    string? ApprovedByName,
    DateTimeOffset? ApprovedAt,
    string? Notes,
    bool IsActive);
[CrossFacilityByDesign(
    "FacilityId selects WHOSE policy to read, not which rows of a shared list to show. A pharmacist opening another site's configuration is doing configuration, gated by the same permission as the save alongside it.")]

public sealed record ListSubstitutionRulesQuery(Guid? FacilityId = null, bool ActiveOnly = true)
    : IQuery<Result<IReadOnlyList<SubstitutionRuleDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:substitution:read";
}

public sealed class ListSubstitutionRulesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSubstitutionRulesQuery, Result<IReadOnlyList<SubstitutionRuleDto>>>
{
    public async Task<Result<IReadOnlyList<SubstitutionRuleDto>>> Handle(
        ListSubstitutionRulesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.SubstitutionRules.AsNoTracking().AsQueryable();

        if (request.ActiveOnly)
            query = query.Where(r => r.IsActive);

        if (request.FacilityId is { } facilityId)
            query = query.Where(r => r.FacilityId == null || r.FacilityId == facilityId);

        var rows = await query
            .Select(r => new
            {
                Rule = r,
                ScopeName = r.ScopeEntityId == null
                    ? null
                    : dbContext.MedicationConcepts.Where(c => c.Id == r.ScopeEntityId).Select(c => c.GenericNameEn).FirstOrDefault()
                      ?? dbContext.ClinicalCatalogItems.Where(i => i.Id == r.ScopeEntityId).Select(i => i.NameEn).FirstOrDefault()
                      ?? dbContext.MedicationSubstitutionGroups.Where(g => g.Id == r.ScopeEntityId).Select(g => g.NameEn).FirstOrDefault(),
                ApprovedByName = r.ApprovedByUserId == null
                    ? null
                    : dbContext.AppUsers.Where(u => u.Id == r.ApprovedByUserId)
                        .Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        // Most specific first: the rule that actually decides a given swap is the one at the top.
        var items = rows
            .OrderByDescending(r => SubstitutionPolicy.Specificity(r.Rule.Scope, r.Rule.FacilityId is not null))
            .ThenBy(r => r.Rule.Decision)
            .Select(r => new SubstitutionRuleDto(
                r.Rule.Id,
                r.Rule.FacilityId,
                r.Rule.AlternativeType,
                r.Rule.Scope,
                r.Rule.ScopeEntityId,
                r.ScopeName,
                r.Rule.Decision,
                r.Rule.EffectiveFrom,
                r.Rule.EffectiveTo,
                r.Rule.ApprovedByUserId,
                r.ApprovedByName,
                r.Rule.ApprovedAt,
                r.Rule.Notes,
                r.Rule.IsActive))
            .ToList();

        return Result.Success<IReadOnlyList<SubstitutionRuleDto>>(items);
    }
}

/// <summary>
/// Writes a substitution rule. Approved as it is saved, by whoever saved it — a rule permitting one
/// molecule to be swapped for another is a therapeutics-committee decision, and the table has to be
/// able to say who took it.
/// </summary>
[CrossFacilityByDesign(
    "FacilityId names the facility this record is written FOR, not a filter on a read. Scoping it would silently redirect the write to the caller's own site rather than narrow a result set, which is a different and worse failure than over-disclosure. Who may write for another facility is answered by the permission on this request.")]
public sealed record SaveSubstitutionRuleCommand(
    SubstitutionRuleScope Scope,
    SubstitutionDecision Decision,
    DateOnly EffectiveFrom,
    Guid? Id = null,
    Guid? FacilityId = null,
    MedicationAlternativeType? AlternativeType = null,
    Guid? ScopeEntityId = null,
    DateOnly? EffectiveTo = null,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:substitution:govern";

    public string EntityName => "SubstitutionRule";

    public string? EntityId => Id?.ToString();

    public string? Summary => $"Substitution {Decision} at {Scope} scope";
}

public sealed class SaveSubstitutionRuleCommandValidator : AbstractValidator<SaveSubstitutionRuleCommand>
{
    public SaveSubstitutionRuleCommandValidator()
    {
        RuleFor(x => x.Scope).IsInEnum();
        RuleFor(x => x.Decision).IsInEnum();
        RuleFor(x => x.Notes).MaximumLength(2000);

        RuleFor(x => x.ScopeEntityId)
            .NotNull()
            .When(x => x.Scope is not SubstitutionRuleScope.Enterprise)
            .WithMessage("A rule about a concept, group or class has to name it.");
    }
}

public sealed class SaveSubstitutionRuleCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<SaveSubstitutionRuleCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SaveSubstitutionRuleCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        if (request.Id is { } id)
        {
            var existing = await dbContext.SubstitutionRules.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

            if (existing is null)
                return Result.Failure<Guid>(Error.NotFound("SubstitutionRule.NotFound", "The rule does not exist."));

            try
            {
                existing.Update(request.Decision, request.EffectiveFrom, request.EffectiveTo, request.Notes);
            }
            catch (ArgumentException ex)
            {
                return Result.Failure<Guid>(Error.Validation("SubstitutionRule.Invalid", ex.Message));
            }

            existing.Approve(userId, clock.UtcNow);

            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success(existing.Id);
        }

        SubstitutionRule rule;

        try
        {
            rule = SubstitutionRule.Create(
                request.Scope, request.Decision, request.EffectiveFrom, request.FacilityId,
                request.AlternativeType, request.ScopeEntityId, request.EffectiveTo, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("SubstitutionRule.Invalid", ex.Message));
        }

        rule.Approve(userId, clock.UtcNow);

        dbContext.SubstitutionRules.Add(rule);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(rule.Id);
    }
}

public sealed record DeactivateSubstitutionRuleCommand(Guid Id)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:substitution:govern";

    public string EntityName => "SubstitutionRule";

    public string? EntityId => Id.ToString();

    public string? Summary => "Substitution rule withdrawn";
}

public sealed class DeactivateSubstitutionRuleCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<DeactivateSubstitutionRuleCommand, Result>
{
    public async Task<Result> Handle(DeactivateSubstitutionRuleCommand request, CancellationToken cancellationToken)
    {
        var rule = await dbContext.SubstitutionRules.FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (rule is null)
            return Result.Failure(Error.NotFound("SubstitutionRule.NotFound", "The rule does not exist."));

        rule.Deactivate();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Acknowledgement ------------------------------------------------------------------------------

public sealed record SubstitutionAcknowledgementDto(
    Guid Id,
    Guid PharmacyOrderId,
    Guid OrderedConceptId,
    string OrderedName,
    Guid ProposedConceptId,
    string ProposedName,
    MedicationAlternativeType AlternativeType,
    Guid? PatientId,
    string? PatientName,
    SubstitutionAcknowledgementStatus Status,
    Guid? PrescriberClarificationId,
    DateTimeOffset RequestedAt,
    DateTimeOffset? DecidedAt,
    string? DecisionNote,
    Guid RequestedByUserId);

public sealed record ListSubstitutionAcknowledgementsQuery(Guid? PharmacyOrderId = null, bool PendingOnly = true)
    : IQuery<Result<IReadOnlyList<SubstitutionAcknowledgementDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:substitution:read";
}

public sealed class ListSubstitutionAcknowledgementsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSubstitutionAcknowledgementsQuery, Result<IReadOnlyList<SubstitutionAcknowledgementDto>>>
{
    public async Task<Result<IReadOnlyList<SubstitutionAcknowledgementDto>>> Handle(
        ListSubstitutionAcknowledgementsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.SubstitutionAcknowledgements.AsNoTracking().AsQueryable();

        if (request.PharmacyOrderId is { } orderId)
            query = query.Where(a => a.PharmacyOrderId == orderId);

        if (request.PendingOnly)
            query = query.Where(a => a.Status == SubstitutionAcknowledgementStatus.Pending);

        var rows = await query
            .Select(a => new
            {
                Ack = a,
                OrderedName = dbContext.MedicationConcepts.Where(c => c.Id == a.OrderedConceptId)
                    .Select(c => c.GenericNameEn).FirstOrDefault(),
                ProposedName = dbContext.MedicationConcepts.Where(c => c.Id == a.ProposedConceptId)
                    .Select(c => c.GenericNameEn).FirstOrDefault(),
                PatientId = dbContext.PharmacyOrders.Where(o => o.Id == a.PharmacyOrderId)
                    .Select(o => (Guid?)o.PatientId).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var patientIds = rows.Where(r => r.PatientId is not null).Select(r => r.PatientId!.Value).Distinct().ToList();

        var patients = patientIds.Count == 0
            ? []
            : await dbContext.Patients.AsNoTracking()
                .Where(p => patientIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, p => p.Name.FirstName + " " + p.Name.LastName, cancellationToken);

        var items = rows
            .OrderBy(r => r.Ack.Status)
            .ThenByDescending(r => r.Ack.RequestedAt)
            .Select(r => new SubstitutionAcknowledgementDto(
                r.Ack.Id,
                r.Ack.PharmacyOrderId,
                r.Ack.OrderedConceptId,
                r.OrderedName ?? string.Empty,
                r.Ack.ProposedConceptId,
                r.ProposedName ?? string.Empty,
                r.Ack.AlternativeType,
                r.PatientId,
                r.PatientId is { } id ? patients.GetValueOrDefault(id) : null,
                r.Ack.Status,
                r.Ack.PrescriberClarificationId,
                r.Ack.RequestedAt,
                r.Ack.DecidedAt,
                r.Ack.DecisionNote,
                r.Ack.RequestedByUserId))
            .ToList();

        return Result.Success<IReadOnlyList<SubstitutionAcknowledgementDto>>(items);
    }
}

/// <summary>
/// Asks the prescriber whether pharmacy may give something else (spec §40), carrying the question
/// through the clarification path (§16) so it reaches the prescriber's task list rather than sitting
/// in a pharmacy table nobody outside pharmacy reads.
/// </summary>
public sealed record RequestSubstitutionAcknowledgementCommand(
    Guid PharmacyOrderId,
    Guid ProposedConceptId,
    Guid? ReasonItemId = null,
    string? Question = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:substitution:request";

    public string EntityName => "SubstitutionAcknowledgement";

    public string? EntityId => PharmacyOrderId.ToString();

    public string? Summary => "Substitution acknowledgement requested";
}

public sealed class RequestSubstitutionAcknowledgementCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<RequestSubstitutionAcknowledgementCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(
        RequestSubstitutionAcknowledgementCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var order = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => o.Id == request.PharmacyOrderId)
            .Select(o => new { o.Id, o.PatientId, o.MedicationConceptId, o.MedicationOrderId, o.OrderVersion, o.MedicationDisplay })
            .FirstOrDefaultAsync(cancellationToken);

        if (order is null)
            return Result.Failure<Guid>(Error.NotFound("PharmacyOrder.NotFound", "The order does not exist."));

        if (order.MedicationConceptId is not { } orderedConceptId)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "PharmacyOrder.Unresolved",
                "The ordered medicine has not been mapped to a pharmacy concept, so there is nothing to substitute for."));
        }

        var alternative = await dbContext.MedicationAlternatives.AsNoTracking()
            .FirstOrDefaultAsync(
                a => a.IsActive
                     && a.MedicationConceptId == orderedConceptId
                     && a.AlternativeConceptId == request.ProposedConceptId,
                cancellationToken);

        if (alternative is null)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "Substitution.NotGoverned",
                "That product is not an approved alternative for the ordered medication."));
        }

        var existing = await dbContext.SubstitutionAcknowledgements
            .FirstOrDefaultAsync(
                a => a.PharmacyOrderId == order.Id
                     && a.OrderedConceptId == orderedConceptId
                     && a.ProposedConceptId == request.ProposedConceptId
                     && a.Status == SubstitutionAcknowledgementStatus.Pending,
                cancellationToken);

        // Asking twice does not ask twice: the prescriber has one question about this swap.
        if (existing is not null)
            return Result.Success(existing.Id);

        SubstitutionAcknowledgement acknowledgement;

        try
        {
            acknowledgement = SubstitutionAcknowledgement.Request(
                order.Id, orderedConceptId, request.ProposedConceptId, alternative.AlternativeType,
                userId, clock.UtcNow, request.ReasonItemId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Substitution.Invalid", ex.Message));
        }

        var prescriberId = await dbContext.MedicationOrders.AsNoTracking()
            .Where(o => o.Id == order.MedicationOrderId)
            .Select(o => (Guid?)o.PrescriberId)
            .FirstOrDefaultAsync(cancellationToken);

        var proposedName = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => c.Id == request.ProposedConceptId)
            .Select(c => c.GenericNameEn)
            .FirstOrDefaultAsync(cancellationToken);

        var clarification = PrescriberClarification.Create(
            order.Id,
            order.OrderVersion,
            VerificationIssueType.Other,
            string.IsNullOrWhiteSpace(request.Question)
                ? $"May we dispense {proposedName} instead of {order.MedicationDisplay}?"
                : request.Question,
            userId,
            clock.UtcNow,
            prescriberId);

        clarification.RaiseRaised(order.PatientId);

        dbContext.PrescriberClarifications.Add(clarification);
        acknowledgement.AttachClarification(clarification.Id);

        dbContext.SubstitutionAcknowledgements.Add(acknowledgement);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(acknowledgement.Id);
    }
}

/// <summary>The prescriber's answer. Declining requires a reason (spec §40).</summary>
public sealed record DecideSubstitutionAcknowledgementCommand(Guid Id, bool Acknowledged, string? Note = null)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:substitution:acknowledge";

    public string EntityName => "SubstitutionAcknowledgement";

    public string? EntityId => Id.ToString();

    public string? Summary => Acknowledged ? "Substitution acknowledged" : "Substitution declined";
}

public sealed class DecideSubstitutionAcknowledgementCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<DecideSubstitutionAcknowledgementCommand, Result>
{
    public async Task<Result> Handle(
        DecideSubstitutionAcknowledgementCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var acknowledgement = await dbContext.SubstitutionAcknowledgements
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (acknowledgement is null)
            return Result.Failure(Error.NotFound("Substitution.NotFound", "The request does not exist."));

        // The answer is the prescriber's. The pharmacist who asked cannot answer their own question
        // -- an account holding both permissions would otherwise turn "the prescriber agreed" into
        // "the pharmacist agreed with themselves", and the dispense gate trusts this row.
        if (acknowledgement.RequestedByUserId == userId)
        {
            return Result.Failure(Error.Forbidden(
                "Substitution.SelfAcknowledgement",
                "You asked for this substitution, so the answer has to come from someone else -- the prescriber."));
        }

        try
        {
            acknowledgement.Decide(request.Acknowledged, userId, clock.UtcNow, request.Note);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("Substitution.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Substitution.AlreadyDecided", ex.Message));
        }

        // The question is answered wherever it was asked, so the prescriber's task closes with it.
        if (acknowledgement.PrescriberClarificationId is { } clarificationId)
        {
            var clarification = await dbContext.PrescriberClarifications
                .FirstOrDefaultAsync(c => c.Id == clarificationId, cancellationToken);

            if (clarification is { Status: ClarificationStatus.Open })
            {
                clarification.Answer(
                    request.Acknowledged ? "Agreed." : request.Note ?? "Declined.", userId, clock.UtcNow);

                var patientId = await dbContext.PharmacyOrders.AsNoTracking()
                    .Where(o => o.Id == acknowledgement.PharmacyOrderId)
                    .Select(o => o.PatientId)
                    .FirstAsync(cancellationToken);

                clarification.RaiseResolved(patientId);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
