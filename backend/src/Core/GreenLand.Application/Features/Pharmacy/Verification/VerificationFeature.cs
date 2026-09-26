using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Pharmacy.Doses;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Pharmacy.Authorization;
using GreenLand.Application.Features.Pharmacy.Cds;
using GreenLand.Application.Features.Pharmacy.Credentials;
using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Application.Features.Pharmacy.DoseSafety;
using GreenLand.Application.Features.Pharmacy.Routing;
using GreenLand.Application.Features.Pharmacy.Stewardship;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Verification;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record VerificationIssueDto(
    Guid Id,
    VerificationIssueType IssueType,
    VerificationIssueSeverity Severity,
    string? Detail,
    Guid? RelatedMedicationConceptId,
    string? RelatedMedicationName,
    string? RuleSource,
    string? RuleVersion,
    bool IsOverridden,
    bool RequiresOverrideReason,
    Guid? OverrideReasonItemId,
    string? OverrideReasonName,
    string? OverrideNotes,
    DateTimeOffset? OverriddenAt);

public sealed record PharmacyVerificationDto(
    Guid Id,
    Guid PharmacyOrderId,
    int OrderVersion,
    Guid PharmacistUserId,
    string PharmacistName,
    VerificationOutcome Outcome,
    DateTimeOffset VerifiedAt,
    string? Notes,
    bool DecisionSupportDegraded,
    bool AppliesToCurrentOrderVersion,
    IReadOnlyList<VerificationIssueDto> Issues);

public sealed record PrescriberClarificationDto(
    Guid Id,
    Guid PharmacyOrderId,
    int OrderVersion,
    VerificationIssueType IssueType,
    string Question,
    Guid RaisedByUserId,
    string RaisedByName,
    DateTimeOffset RaisedAt,
    Guid? PrescriberUserId,
    ClarificationStatus Status,
    string? Response,
    DateTimeOffset? RespondedAt);

// ---- Safety context --------------------------------------------------------------------------

/// <summary>
/// What the pharmacist needs on screen before deciding (spec §16, §18). Read-only, assembled from
/// the authoritative owners: allergies come from the EMR record, formulary from pharmacy governance,
/// stock from Inventory. Pharmacy computes no pharmacological knowledge of its own here -- the
/// findings a pharmacist records are their clinical judgement, not a fabricated rule engine's.
/// </summary>
public sealed record VerificationContextDto(
    Guid PharmacyOrderId,
    int OrderVersion,
    Guid PatientId,
    string PatientName,
    string? PatientMrn,
    DateOnly? DateOfBirth,
    string MedicationDisplay,
    Guid? MedicationConceptId,
    bool IsControlled,
    bool IsHighAlert,
    bool IsHazardous,
    bool RequiresRenalAdjustment,
    bool RequiresHepaticAdjustment,
    Guid? LasaGroupItemId,
    // Other medications in the same look-alike/sound-alike group -- the ones this could be
    // confused with (spec §21).
    IReadOnlyList<string> LasaSiblings,
    AntimicrobialRestrictionLevel AntimicrobialLevel,
    FormularyStatus? FormularyStatus,
    bool RequiresFormularyApproval,
    IReadOnlyList<string> ActiveAllergies,
    IReadOnlyList<string> OtherActiveMedications,
    // Decision-support findings the EMR knowledge base already produced for this order (spec §17).
    // Pharmacy consumes them rather than re-implementing the rules, and carries the rule source and
    // version through onto any finding the pharmacist accepts.
    IReadOnlyList<DecisionSupportFindingDto> DecisionSupportFindings,
    // True when the knowledge base holds no rules at all. Surfaced rather than hidden: the spec
    // forbids implying that checks succeeded when they could not run (§17).
    bool DecisionSupportUnavailable,
    PharmacyVerificationDto? LatestVerification,
    IReadOnlyList<PrescriberClarificationDto> OpenClarifications,
    // The patient's weight, renal and hepatic function with their ages, and whether any the order
    // needs is missing or too old to verify against (spec §20, §35; HIS-055).
    PatientParametersDto PatientParameters);

/// <summary>One alert the EMR's decision-support engine raised for this order, mapped to pharmacy's finding vocabulary.</summary>
public sealed record DecisionSupportFindingDto(
    Guid ClinicalAlertId,
    VerificationIssueType IssueType,
    VerificationIssueSeverity Severity,
    string Message,
    string? Recommendation,
    string RuleSource,
    string RuleVersion,
    bool AlreadyOverridden);

public sealed record GetVerificationContextQuery(Guid PharmacyOrderId)
    : IQuery<Result<VerificationContextDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:verification:read";
}

public sealed class GetVerificationContextQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock, IOptions<PharmacyOptions> options)
    : IRequestHandler<GetVerificationContextQuery, Result<VerificationContextDto>>
{
    public async Task<Result<VerificationContextDto>> Handle(
        GetVerificationContextQuery request, CancellationToken cancellationToken)
    {
        var order = await dbContext.PharmacyOrders.AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == request.PharmacyOrderId, cancellationToken);

        if (order is null)
            return Result.Failure<VerificationContextDto>(Error.NotFound("PharmacyOrder.NotFound", "The requested pharmacy order does not exist."));

        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        var patient = await dbContext.Patients.AsNoTracking()
            .Where(p => p.Id == order.PatientId)
            .Select(p => new { p.Mrn, p.Name.FirstName, p.Name.LastName, p.DateOfBirth })
            .FirstOrDefaultAsync(cancellationToken);

        var concept = order.MedicationConceptId is { } conceptId
            ? await dbContext.MedicationConcepts.AsNoTracking()
                .Where(c => c.Id == conceptId)
                .Select(c => new
                {
                    c.IsControlled, c.IsHighAlert, c.IsHazardous,
                    c.RequiresRenalAdjustment, c.RequiresHepaticAdjustment, c.LasaGroupItemId,
                    c.AntimicrobialLevel,
                })
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        var formulary = order.MedicationConceptId is { } formularyConceptId
            ? await dbContext.FormularyEntries.AsNoTracking()
                .Where(f => f.MedicationConceptId == formularyConceptId
                            && f.EffectiveFrom <= today
                            && (f.EffectiveTo == null || f.EffectiveTo >= today))
                .OrderByDescending(f => f.Version)
                .Select(f => new { f.Status, f.RequiresApproval })
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        // The EMR allergy record is authoritative; pharmacy only reads it (spec §19).
        var allergies = await dbContext.Allergies.AsNoTracking()
            .Where(a => a.PatientId == order.PatientId && a.Status == Domain.Entities.Emr.AllergyStatus.Active)
            .OrderByDescending(a => a.Criticality)
            .Select(a => a.Allergen + " (" + a.Severity.ToString() + ")")
            .Take(25)
            .ToListAsync(cancellationToken);

        var otherMedications = (await dbContext.PharmacyOrders.AsNoTracking()
                .Where(o => o.PatientId == order.PatientId
                            && o.Id != order.Id
                            && o.Status != PharmacyOrderStatus.Cancelled
                            && o.Status != PharmacyOrderStatus.Rejected)
                .Select(o => new { o.ReceivedAt, o.MedicationDisplay })
                .ToListAsync(cancellationToken))
            .OrderByDescending(o => o.ReceivedAt)
            .Select(o => o.MedicationDisplay)
            .Take(25)
            .ToList();

        // Members of the same LASA group are exactly the medications this one could be mistaken for
        // (spec §21), so they are named rather than left as an unexplained warning icon.
        var lasaSiblings = concept?.LasaGroupItemId is { } lasaGroup
            ? await dbContext.MedicationConcepts.AsNoTracking()
                .Where(c => c.LasaGroupItemId == lasaGroup && c.Id != order.MedicationConceptId && c.IsActive)
                .Select(c => c.GenericNameEn + (c.StrengthDisplay == null ? "" : " " + c.StrengthDisplay))
                .Take(10)
                .ToListAsync(cancellationToken)
            : [];

        var findings = await DecisionSupportReader.ForOrderAsync(dbContext, order, cancellationToken);

        // "No findings" and "nothing could be checked" are different answers, and the pharmacist has
        // to be able to tell them apart (spec §17).
        var knowledgeBaseEmpty =
            !await dbContext.DrugInteractionRules.AsNoTracking().AnyAsync(r => r.IsActive, cancellationToken)
            && !await dbContext.AllergyCrossReactivityRules.AsNoTracking().AnyAsync(r => r.IsActive, cancellationToken)
            && !await dbContext.MedicationDoseRules.AsNoTracking().AnyAsync(r => r.IsActive, cancellationToken);

        var latest = await VerificationReader.LatestForOrderAsync(dbContext, order.Id, cancellationToken);

        var clarifications = await VerificationReader.ClarificationsAsync(
            dbContext, order.Id, openOnly: true, cancellationToken);

        var parameters = await PatientParameterEvaluation.ForOrderAsync(
            dbContext, options.Value, order, clock.UtcNow, cancellationToken);

        return Result.Success(new VerificationContextDto(
            order.Id,
            order.OrderVersion,
            order.PatientId,
            patient is null ? string.Empty : $"{patient.FirstName} {patient.LastName}",
            patient?.Mrn,
            patient?.DateOfBirth,
            order.MedicationDisplay,
            order.MedicationConceptId,
            concept?.IsControlled ?? false,
            concept?.IsHighAlert ?? false,
            concept?.IsHazardous ?? false,
            concept?.RequiresRenalAdjustment ?? false,
            concept?.RequiresHepaticAdjustment ?? false,
            concept?.LasaGroupItemId,
            lasaSiblings,
            concept?.AntimicrobialLevel ?? AntimicrobialRestrictionLevel.NotAntimicrobial,
            formulary?.Status,
            formulary?.RequiresApproval ?? false,
            allergies,
            otherMedications,
            findings,
            knowledgeBaseEmpty,
            latest is null ? null : latest with { AppliesToCurrentOrderVersion = latest.OrderVersion == order.OrderVersion },
            clarifications,
            parameters));
    }
}

/// <summary>
/// Reads the decision-support alerts the EMR already raised for an order and maps them onto the
/// pharmacy finding vocabulary (spec §17). Pharmacy deliberately does not re-run the rules: the
/// knowledge base is governed in one place, and a second implementation would be a second opinion.
/// </summary>
internal static class DecisionSupportReader
{
    internal static async Task<List<DecisionSupportFindingDto>> ForOrderAsync(
        IApplicationDbContext dbContext, PharmacyOrder order, CancellationToken cancellationToken)
    {
        var alerts = await dbContext.ClinicalAlerts.AsNoTracking()
            .Where(a => a.PatientId == order.PatientId
                        && a.RelatedEntityType == "MedicationOrder"
                        && a.RelatedEntityId == order.MedicationOrderId)
            .Take(50)
            .ToListAsync(cancellationToken);

        return alerts.Select(a => new DecisionSupportFindingDto(
            a.Id,
            MapIssueType(a.AlertType),
            MapSeverity(a.Severity),
            a.Message,
            a.Recommendation,
            a.Source,
            a.RuleVersion.ToString(System.Globalization.CultureInfo.InvariantCulture),
            a.Status == Domain.Entities.Emr.ClinicalAlertStatus.Overridden)).ToList();
    }

    private static VerificationIssueType MapIssueType(Domain.Entities.Emr.ClinicalAlertType type) => type switch
    {
        Domain.Entities.Emr.ClinicalAlertType.AllergyWarning => VerificationIssueType.Allergy,
        Domain.Entities.Emr.ClinicalAlertType.AllergyCrossReactivity => VerificationIssueType.Allergy,
        Domain.Entities.Emr.ClinicalAlertType.DrugInteraction => VerificationIssueType.DrugInteraction,
        Domain.Entities.Emr.ClinicalAlertType.DoseOutOfRange => VerificationIssueType.DoseOutOfRange,
        Domain.Entities.Emr.ClinicalAlertType.DuplicateOrder => VerificationIssueType.DuplicateTherapy,
        Domain.Entities.Emr.ClinicalAlertType.DuplicateTherapeuticClass => VerificationIssueType.DuplicateTherapy,
        _ => VerificationIssueType.Other,
    };

    /// <summary>
    /// The EMR grades alerts on three levels and pharmacy on four. Critical maps to Contraindicated
    /// and Warning to Significant, so an imported finding still lands in the band that requires a
    /// coded override reason (spec §17).
    /// </summary>
    private static VerificationIssueSeverity MapSeverity(Domain.Entities.Emr.ClinicalAlertSeverity severity) => severity switch
    {
        Domain.Entities.Emr.ClinicalAlertSeverity.Critical => VerificationIssueSeverity.Contraindicated,
        Domain.Entities.Emr.ClinicalAlertSeverity.Warning => VerificationIssueSeverity.Significant,
        _ => VerificationIssueSeverity.Informational,
    };
}

internal static class VerificationReader
{
    internal static async Task<PharmacyVerificationDto?> LatestForOrderAsync(
        IApplicationDbContext dbContext, Guid pharmacyOrderId, CancellationToken cancellationToken)
    {
        var verifications = await ForOrderAsync(dbContext, pharmacyOrderId, cancellationToken);

        return verifications.FirstOrDefault();
    }

    internal static async Task<List<PharmacyVerificationDto>> ForOrderAsync(
        IApplicationDbContext dbContext, Guid pharmacyOrderId, CancellationToken cancellationToken)
    {
        // Newest-first is applied after materializing: SQLite cannot ORDER BY a DateTimeOffset, and a
        // single order's verification history is a handful of rows.
        var verifications = (await dbContext.PharmacyVerifications.AsNoTracking()
                .Where(v => v.PharmacyOrderId == pharmacyOrderId)
                .ToListAsync(cancellationToken))
            .OrderByDescending(v => v.VerifiedAt)
            .ToList();

        if (verifications.Count == 0)
            return [];

        var ids = verifications.Select(v => v.Id).ToList();

        var issues = await dbContext.VerificationIssues.AsNoTracking()
            .Where(i => ids.Contains(i.PharmacyVerificationId))
            .ToListAsync(cancellationToken);

        var pharmacistIds = verifications.Select(v => v.PharmacistUserId).Distinct().ToList();
        var pharmacists = await dbContext.AppUsers.AsNoTracking()
            .Where(u => pharmacistIds.Contains(u.Id))
            .Select(u => new { u.Id, u.Name.FirstName, u.Name.LastName })
            .ToDictionaryAsync(u => u.Id, u => $"{u.FirstName} {u.LastName}", cancellationToken);

        var conceptIds = issues.Where(i => i.RelatedMedicationConceptId is not null)
            .Select(i => i.RelatedMedicationConceptId!.Value).Distinct().ToList();
        var conceptNames = conceptIds.Count == 0
            ? []
            : await dbContext.MedicationConcepts.AsNoTracking()
                .Where(c => conceptIds.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, c => c.GenericNameEn, cancellationToken);

        var reasonIds = issues.Where(i => i.OverrideReasonItemId is not null)
            .Select(i => i.OverrideReasonItemId!.Value).Distinct().ToList();
        var reasonNames = reasonIds.Count == 0
            ? []
            : await dbContext.ClinicalCatalogItems.AsNoTracking()
                .Where(i => reasonIds.Contains(i.Id))
                .ToDictionaryAsync(i => i.Id, i => i.NameEn, cancellationToken);

        return verifications.Select(v => new PharmacyVerificationDto(
            v.Id,
            v.PharmacyOrderId,
            v.OrderVersion,
            v.PharmacistUserId,
            pharmacists.GetValueOrDefault(v.PharmacistUserId, string.Empty),
            v.Outcome,
            v.VerifiedAt,
            v.Notes,
            v.DecisionSupportDegraded,
            false,
            issues.Where(i => i.PharmacyVerificationId == v.Id).Select(i => new VerificationIssueDto(
                i.Id,
                i.IssueType,
                i.Severity,
                i.Detail,
                i.RelatedMedicationConceptId,
                i.RelatedMedicationConceptId is { } c ? conceptNames.GetValueOrDefault(c) : null,
                i.RuleSource,
                i.RuleVersion,
                i.IsOverridden,
                i.RequiresOverrideReason,
                i.OverrideReasonItemId,
                i.OverrideReasonItemId is { } r ? reasonNames.GetValueOrDefault(r) : null,
                i.OverrideNotes,
                i.OverriddenAt)).ToList())).ToList();
    }

    internal static async Task<List<PrescriberClarificationDto>> ClarificationsAsync(
        IApplicationDbContext dbContext, Guid? pharmacyOrderId, bool openOnly, CancellationToken cancellationToken)
    {
        var query = dbContext.PrescriberClarifications.AsNoTracking();

        if (pharmacyOrderId is { } orderId)
            query = query.Where(c => c.PharmacyOrderId == orderId);

        if (openOnly)
            query = query.Where(c => c.Status == ClarificationStatus.Open);

        var rows = (await query
                .Select(c => new
                {
                    Clarification = c,
                    RaisedBy = dbContext.AppUsers.Where(u => u.Id == c.RaisedByUserId)
                        .Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
                })
                .Take(200)
                .ToListAsync(cancellationToken))
            .OrderByDescending(r => r.Clarification.RaisedAt)
            .ToList();

        return rows.Select(r => new PrescriberClarificationDto(
            r.Clarification.Id,
            r.Clarification.PharmacyOrderId,
            r.Clarification.OrderVersion,
            r.Clarification.IssueType,
            r.Clarification.Question,
            r.Clarification.RaisedByUserId,
            r.RaisedBy ?? string.Empty,
            r.Clarification.RaisedAt,
            r.Clarification.PrescriberUserId,
            r.Clarification.Status,
            r.Clarification.Response,
            r.Clarification.RespondedAt)).ToList();
    }
}

public sealed record GetOrderVerificationsQuery(Guid PharmacyOrderId)
    : IQuery<Result<IReadOnlyList<PharmacyVerificationDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:verification:read";
}

public sealed class GetOrderVerificationsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetOrderVerificationsQuery, Result<IReadOnlyList<PharmacyVerificationDto>>>
{
    public async Task<Result<IReadOnlyList<PharmacyVerificationDto>>> Handle(
        GetOrderVerificationsQuery request, CancellationToken cancellationToken)
    {
        var rows = await VerificationReader.ForOrderAsync(dbContext, request.PharmacyOrderId, cancellationToken);

        return Result.Success<IReadOnlyList<PharmacyVerificationDto>>(rows);
    }
}

// ---- Verify ----------------------------------------------------------------------------------

public sealed record VerificationIssueInput(
    VerificationIssueType IssueType,
    VerificationIssueSeverity Severity,
    string? Detail = null,
    Guid? RelatedMedicationConceptId = null,
    bool Override = false,
    Guid? OverrideReasonItemId = null,
    string? OverrideNotes = null);

/// <summary>
/// Records the pharmacist's clinical decision on the order's current version (spec §16).
///
/// <paramref name="OrderVersion"/> is the concurrency guard: if the clinical order was amended while
/// the pharmacist was reviewing, the command is refused rather than attaching a verification of text
/// nobody read (spec §53.5 "stale order modification cannot overwrite a newer verified order").
/// </summary>
/// <param name="OverrideStaleParameters">Verify although a required patient parameter is missing or stale (spec §35). Needs <see cref="OverrideStaleParametersPermissionCode"/> and a reason; the override is recorded as an overridden finding.</param>
/// <summary>
/// What the hold did, carried back to the pharmacist who signed (spec §8.1; HIS-109).
///
/// <para>
/// The reservation service has always produced this and the verification handler has always thrown
/// it away, so a pharmacist signed an order and was told nothing about whether its stock had been
/// claimed. The one thing that must not change while making it visible: <b>verification never fails
/// for want of stock</b>. A hold that cannot be placed is reported as not placed and the dispense
/// goes on exactly as before.
/// </para>
///
/// <para>
/// There is no "held 2 of 3": <c>StockGateway.ReserveAsync</c> is all-or-nothing, so either the
/// whole quantity is held or none of it is and <see cref="Reason"/> says which of about ten specific
/// things stopped it — "No eligible lot to hold at this location" being the nearest thing to a short
/// lot. A partial hold would be a multi-lot reservation, which does not exist.
/// </para>
/// </summary>
public sealed record VerificationReservationDto(
    bool Held,
    Guid? ReservationId,
    /// <summary>Stock units held, null when nothing was held. Stock units, not dispensing units: this is what Inventory took off the shelf.</summary>
    decimal? HeldStockQuantity,
    string Reason);

/// <summary>The signature, and what it did to the stock (HIS-109).</summary>
public sealed record VerificationResultDto(Guid Id, VerificationReservationDto? Reservation);

public sealed record VerifyPharmacyOrderCommand(
    Guid PharmacyOrderId,
    int OrderVersion,
    VerificationOutcome Outcome,
    string? Notes,
    bool DecisionSupportDegraded,
    IReadOnlyList<VerificationIssueInput>? Issues,
    bool OverrideStaleParameters = false,
    string? StaleParameterOverrideReason = null,
    /// <summary>The coded reason for working out of hours, where the location asks for one (spec §14; HIS-091).</summary>
    Guid? AfterHoursReasonItemId = null) : ICommand<Result<VerificationResultDto>>, IRequirePermission, IAuditableAction
{
    /// <summary>Seeded to no role: an override of the staleness policy is granted per person and audited, never bundled into a job title.</summary>
    public const string OverrideStaleParametersPermissionCode = "pharmacy:verify:override-stale-parameters";

    public string PermissionCode => "pharmacy:verification:perform";

    public string EntityName => "PharmacyVerification";

    public string? EntityId => PharmacyOrderId.ToString();

    public string? Summary => OverrideStaleParameters
        ? $"Pharmacy order {PharmacyOrderId} verified as {Outcome}; STALE PARAMETER OVERRIDE: {StaleParameterOverrideReason}"
        : $"Pharmacy order {PharmacyOrderId} verified as {Outcome}";
}

public sealed class VerifyPharmacyOrderCommandValidator : AbstractValidator<VerifyPharmacyOrderCommand>
{
    public VerifyPharmacyOrderCommandValidator()
    {
        RuleFor(x => x.PharmacyOrderId).NotEmpty();
        RuleFor(x => x.OrderVersion).GreaterThan(0);
        RuleFor(x => x.Outcome).IsInEnum();
        RuleFor(x => x.Notes).MaximumLength(4000);
        RuleFor(x => x.Notes).NotEmpty().When(x => x.Outcome is VerificationOutcome.NotVerified)
            .WithMessage("A rejected verification requires a reason.");
        RuleFor(x => x.StaleParameterOverrideReason).NotEmpty().MinimumLength(10).MaximumLength(500)
            .When(x => x.OverrideStaleParameters)
            .WithMessage("Overriding a missing or stale patient parameter needs a reason of 10 to 500 characters.");
        RuleForEach(x => x.Issues).ChildRules(issue =>
        {
            issue.RuleFor(i => i.IssueType).IsInEnum();
            issue.RuleFor(i => i.Severity).IsInEnum();
            issue.RuleFor(i => i.Detail).MaximumLength(2000);
            issue.RuleFor(i => i.OverrideNotes).MaximumLength(2000);
        });
    }
}

public sealed class VerifyPharmacyOrderCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock, IOptions<PharmacyOptions> options,
    IPharmacyReservationService reservations,
    IDecisionSupportGateway decisionSupportGateway,
    ICdsRuleResolver cdsRules)
    : IRequestHandler<VerifyPharmacyOrderCommand, Result<VerificationResultDto>>
{
    public async Task<Result<VerificationResultDto>> Handle(VerifyPharmacyOrderCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } pharmacistId)
            return Result.Failure<VerificationResultDto>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        // A licence, not a job title, is what makes verifying lawful (spec §42; HIS-098). Checked at
        // the act rather than at login, because a licence can expire between the two.
        if (await PharmacyCredentialGate.CheckAsync(
                dbContext, pharmacistId, DateOnly.FromDateTime(clock.UtcNow.UtcDateTime), cancellationToken)
            is { } credentialBlock)
        {
            return Result.Failure<VerificationResultDto>(credentialBlock);
        }

        var order = await dbContext.PharmacyOrders.FirstOrDefaultAsync(o => o.Id == request.PharmacyOrderId, cancellationToken);

        if (order is null)
            return Result.Failure<VerificationResultDto>(Error.NotFound("PharmacyOrder.NotFound", "The requested pharmacy order does not exist."));

        if (order.OrderVersion != request.OrderVersion)
        {
            return Result.Failure<VerificationResultDto>(Error.Conflict(
                "PharmacyOrder.VersionChanged",
                "This order was amended while you were reviewing it. Reload and review the current version."));
        }

        if (order.IsClosed)
            return Result.Failure<VerificationResultDto>(Error.Conflict("PharmacyOrder.Closed", $"An order in status '{order.Status}' can no longer be verified."));

        // A medication that has not been mapped to the catalog cannot be checked against formulary,
        // interactions or stock -- verifying it would be a signature on an unknown (spec §15).
        if (order.MedicationConceptId is null)
        {
            return Result.Failure<VerificationResultDto>(Error.Conflict(
                "PharmacyOrder.MedicationUnresolved",
                "Map this order to a catalog medication before verifying it."));
        }

        var now = clock.UtcNow;

        // A restricted or non-formulary medicine needs somebody's authorization before a pharmacist
        // signs for it (spec §6; HIS-085). An emergency override counts: it was taken deliberately
        // and is already queued for review. Only a positive verification is gated -- a clarification,
        // a hold or a rejection is not a signature.
        if (request.Outcome is VerificationOutcome.Verified or VerificationOutcome.VerifiedWithIntervention
            && await PharmacyAuthorizationGate.RequiresAuthorizationAsync(
                dbContext, order.MedicationConceptId, DateOnly.FromDateTime(now.UtcDateTime), cancellationToken)
            && !await PharmacyAuthorizationGate.IsAuthorizedAsync(dbContext, order.Id, cancellationToken))
        {
            return Result.Failure<VerificationResultDto>(Error.Conflict(
                "PharmacyOrder.AuthorizationRequired",
                "This medicine is restricted or off formulary. Raise an authorization request, or record an emergency override, before verifying it."));
        }

        // Stewardship (spec §23; HIS-089). §6's gate above asks whether the formulary restricts this
        // medicine; this asks whether the hospital's stewardship programme polices this antimicrobial
        // level, which is a different question with a different answer — a formulary-approved
        // carbapenem is still a carbapenem. Only a positive verification is gated: a clarification or
        // a rejection is not a signature.
        if (request.Outcome is VerificationOutcome.Verified or VerificationOutcome.VerifiedWithIntervention)
        {
            var stewardship = await new AntimicrobialPolicyResolver(dbContext).ResolveAsync(
                await PharmacyFacilityLocator.OfLocationAsync(dbContext, order.PharmacyLocationId, cancellationToken),
                cancellationToken);

            var level = await AntimicrobialStewardshipGate.LevelOfAsync(dbContext, order.MedicationConceptId, cancellationToken);

            if (AntimicrobialStewardshipGate.RequiresAuthorization(level, stewardship.AuthorizationThreshold)
                && !await PharmacyAuthorizationGate.IsAuthorizedAsync(dbContext, order.Id, cancellationToken))
            {
                return Result.Failure<VerificationResultDto>(Error.Conflict(
                    "PharmacyOrder.StewardshipAuthorizationRequired",
                    $"This antimicrobial is {level} and this hospital requires stewardship approval at {stewardship.AuthorizationThreshold} and above. "
                    + "Raise an authorization request, or record an emergency override, before verifying it."));
            }
        }

        // The staleness policy (spec §20, §35): a renal- or hepatic-flagged medication, or a child,
        // is not verified against a weight or a lab that is missing or older than the facility's
        // limit for this order's risk class. A clarification, a hold or a rejection is not a
        // signature and is not gated.
        //
        // HIS-088 made the answer depend on the class. For an ordinary order a stale parameter is a
        // block with a documented override behind it, which is right: the alternative is a
        // pharmacist who works around the system. For a high-alert or paediatric order it is a
        // refusal, because there the missing number is the dose.
        var staleOverride = new List<string>();
        var parameters = await PatientParameterEvaluation.ForOrderAsync(
            dbContext, options.Value, order, now, cancellationToken);

        if (request.Outcome is VerificationOutcome.Verified or VerificationOutcome.VerifiedWithIntervention
            && parameters.VerificationBlocked)
        {
            if (!parameters.StaleOverrideAllowed)
            {
                return Result.Failure<VerificationResultDto>(Error.Conflict(
                    "PharmacyVerification.ParametersRefused",
                    $"This is a {parameters.RiskClass} order, where a missing or stale parameter cannot be overridden: "
                    + string.Join(" ", parameters.BlockingReasons)
                    + " Record the measurement before verifying."));
            }

            var allowed = request.OverrideStaleParameters
                && currentUser.HasPermission(VerifyPharmacyOrderCommand.OverrideStaleParametersPermissionCode)
                && !string.IsNullOrWhiteSpace(request.StaleParameterOverrideReason);

            if (!allowed)
            {
                return Result.Failure<VerificationResultDto>(Error.Conflict(
                    "PharmacyVerification.ParametersStale",
                    "The patient parameters this medication needs are missing or too old to verify against: "
                    + string.Join(" ", parameters.BlockingReasons)
                    + " Update the chart, or override with the stale-parameter permission and a reason."));
            }

            staleOverride.AddRange(parameters.BlockingReasons);
        }

        // What the knowledge source actually said, asked here rather than taken from the client
        // (spec §17; HIS-087). A call that failed and a call that found nothing are the same empty
        // list and utterly different facts, so the status decides "degraded", not the caller.
        var decisionSupport = await decisionSupportGateway.EvaluateAsync(order, cancellationToken);

        var governedRules = await cdsRules.ResolveAllAsync(
            await PharmacyFacilityLocator.OfLocationAsync(dbContext, order.PharmacyLocationId, cancellationToken),
            DateOnly.FromDateTime(now.UtcDateTime),
            cancellationToken);

        PharmacyVerification verification;

        try
        {
            verification = PharmacyVerification.Create(
                order.Id, order.OrderVersion, pharmacistId, request.Outcome, now,
                request.Notes,
                // The client may also report a degradation it saw; the server's own answer stands
                // beside it and either one degrades the record.
                decisionSupport.IsDegraded || request.DecisionSupportDegraded,
                decisionSupport.FailureReason,
                decisionSupport.KnowledgeSourceVersion);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<VerificationResultDto>(Error.Validation("PharmacyVerification.InvalidRequest", ex.Message));
        }

        var issueResult = await BuildIssuesAsync(
            verification.Id, request.Issues, pharmacistId, now, governedRules, cancellationToken);
        if (issueResult.IsFailure)
            return Result.Failure<VerificationResultDto>(issueResult.FirstError);

        var issues = issueResult.Value;

        // The override is a finding on the record, overridden by the pharmacist with their reason,
        // so the verification history shows what was missing and who accepted that.
        if (staleOverride.Count > 0)
        {
            var overridden = VerificationIssue.Create(
                verification.Id, VerificationIssueType.MonitoringRequired, VerificationIssueSeverity.Monitor,
                "Verified with missing or stale patient parameters: " + string.Join(" ", staleOverride));
            overridden.Override(pharmacistId, now, null, request.StaleParameterOverrideReason);
            issues.Add(overridden);
        }

        await unitOfWork.Repository<PharmacyVerification>().AddAsync(verification, cancellationToken);
        dbContext.VerificationIssues.AddRange(issues);

        // Every rule that judged this signature, with the clinical rule's version and the catalogue
        // version that decided how loudly it was shown (spec §17).
        foreach (var finding in decisionSupport.Findings)
        {
            var rule = governedRules[finding.Kind];

            dbContext.VerificationRuleEvaluations.Add(VerificationRuleEvaluation.Create(
                verification.Id,
                finding.Kind,
                finding.Source,
                rule.Severity,
                rule.IsInterruptive,
                finding.AlreadyOverridden
                || issues.Any(i => i.IsOverridden && i.IssueType == finding.IssueType),
                rule.Id,
                rule.Version == 0 ? null : rule.Version,
                finding.RuleVersion));
        }

        // The dose arithmetic as it stood at the signature (spec §20; HIS-088). Kept whatever the
        // outcome: a rejection explained by a dose four times the paediatric limit is exactly the
        // record worth having, and recomputing it later would recompute it against a chart that has
        // since moved.
        var calculation = await DoseCalculationService.ComputeAsync(
            dbContext, order, parameters, new DoseCalculationInputs(), pharmacistId, now, cancellationToken);
        calculation.AttachToVerification(verification.Id);
        dbContext.DoseCalculations.Add(calculation);

        // Out of hours (spec §14; HIS-091). The record is kept whatever the outcome — what happened
        // in the building last night is a question about the night. A location that demands a coded
        // reason gets one before the signature, not after.
        if (await AfterHoursStamp.RequiresReasonAsync(dbContext, order.PharmacyLocationId, now, cancellationToken)
            && request.AfterHoursReasonItemId is null)
        {
            return Result.Failure<VerificationResultDto>(Error.Validation(
                "PharmacyVerification.AfterHoursReasonRequired",
                "This location is closed and requires a coded reason for working out of hours."));
        }

        await AfterHoursStamp.RecordIfClosedAsync(
            dbContext, order.PharmacyLocationId, AfterHoursAction.Verification, pharmacistId, now, cancellationToken,
            order.Id, order.PatientId, request.AfterHoursReasonItemId);

        ApplyOutcomeToOrder(order, request.Outcome, now);
        verification.RaiseVerified(order.PatientId);

        // A verified order claims its stock when policy says so (spec §8.1; HIS-074), inside the
        // same transaction as the signature; a rejection gives any earlier hold back. Neither can
        // fail the verification: a hold that cannot be placed is simply not placed.
        PharmacyReservationOutcome? reservation = null;

        if (request.Outcome is VerificationOutcome.Verified or VerificationOutcome.VerifiedWithIntervention)
            reservation = await reservations.ReserveForVerifiedOrderAsync(order, cancellationToken);
        else if (request.Outcome is VerificationOutcome.NotVerified)
            await reservations.ReleaseForOrderAsync(order, expired: false, cancellationToken);

        // The first-dose clock starts here (spec §12; HIS-120): verification is the moment the ward
        // can reasonably expect the medicine, and it is the last point at which pharmacy is
        // unambiguously the one holding it. Inside the same transaction as the signature, so an
        // order can never be verified without the clock starting.
        if (request.Outcome is VerificationOutcome.Verified or VerificationOutcome.VerifiedWithIntervention)
            await FirstDoseClock.StartAsync(dbContext, order, now, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new VerificationResultDto(
            verification.Id,
            reservation is null
                ? null
                : new VerificationReservationDto(
                    reservation.Reserved, reservation.ReservationId, reservation.StockQuantity, reservation.Reason)));
    }

    /// <summary>
    /// Moves the fulfilment queue in step with the clinical decision. The decision itself lives on the
    /// verification record; this is only where the order goes next (spec §16, §24).
    /// </summary>
    private static void ApplyOutcomeToOrder(PharmacyOrder order, VerificationOutcome outcome, DateTimeOffset at)
    {
        switch (outcome)
        {
            case VerificationOutcome.Verified:
            case VerificationOutcome.VerifiedWithIntervention:
                order.MarkReadyForPreparation(at);
                break;
            case VerificationOutcome.ClarificationRequired:
                order.MarkAwaitingClarification(at);
                break;
            case VerificationOutcome.NotVerified:
                order.MarkRejected(at);
                break;
            case VerificationOutcome.OnHold:
                order.MarkOnHold(at);
                break;
        }
    }

    private async Task<Result<List<VerificationIssue>>> BuildIssuesAsync(
        Guid verificationId,
        IReadOnlyList<VerificationIssueInput>? inputs,
        Guid pharmacistId,
        DateTimeOffset now,
        IReadOnlyDictionary<CdsRuleKind, CdsRuleDto> governedRules,
        CancellationToken cancellationToken)
    {
        var issues = new List<VerificationIssue>();

        foreach (var input in inputs ?? [])
        {
            // The severity the finding is judged at is the governed one where this hospital treats
            // the kind more seriously than the pharmacist marked it -- which is what decides whether
            // overriding it needs a coded reason (spec §17; HIS-087).
            var governed = CdsRuleKinds.ForIssueType(input.IssueType) is { } kind
                ? CdsRuleKinds.EffectiveSeverity(input.Severity, governedRules[kind].Severity)
                : input.Severity;

            var rule = CdsRuleKinds.ForIssueType(input.IssueType) is { } ruleKind ? governedRules[ruleKind] : null;

            var issue = VerificationIssue.Create(
                verificationId, input.IssueType, governed, input.Detail, input.RelatedMedicationConceptId,
                rule?.Source, rule is null or { Version: 0 } ? null : rule.Version.ToString(System.Globalization.CultureInfo.InvariantCulture));

            if (input.Override)
            {
                if (input.OverrideReasonItemId is { } reasonId)
                {
                    var reasonValid = await dbContext.ClinicalCatalogItems.AsNoTracking()
                        .AnyAsync(i => i.Id == reasonId && i.IsActive, cancellationToken);

                    if (!reasonValid)
                    {
                        return Result.Failure<List<VerificationIssue>>(Error.Validation(
                            "PharmacyVerification.InvalidOverrideReason", "The selected override reason is not an active reference value."));
                    }
                }

                try
                {
                    issue.Override(pharmacistId, now, input.OverrideReasonItemId, input.OverrideNotes);
                }
                catch (ArgumentException ex)
                {
                    return Result.Failure<List<VerificationIssue>>(Error.Validation("PharmacyVerification.OverrideReasonRequired", ex.Message));
                }
            }

            issues.Add(issue);
        }

        return Result.Success(issues);
    }
}

// ---- Clarifications --------------------------------------------------------------------------

public sealed record RaiseClarificationCommand(
    Guid PharmacyOrderId,
    VerificationIssueType IssueType,
    string Question) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:verification:perform";

    public string EntityName => "PrescriberClarification";

    public string? EntityId => PharmacyOrderId.ToString();
}

public sealed class RaiseClarificationCommandValidator : AbstractValidator<RaiseClarificationCommand>
{
    public RaiseClarificationCommandValidator()
    {
        RuleFor(x => x.PharmacyOrderId).NotEmpty();
        RuleFor(x => x.IssueType).IsInEnum();
        RuleFor(x => x.Question).NotEmpty().MaximumLength(2000);
    }
}

public sealed class RaiseClarificationCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<RaiseClarificationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RaiseClarificationCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var order = await dbContext.PharmacyOrders.FirstOrDefaultAsync(o => o.Id == request.PharmacyOrderId, cancellationToken);

        if (order is null)
            return Result.Failure<Guid>(Error.NotFound("PharmacyOrder.NotFound", "The requested pharmacy order does not exist."));

        if (order.IsClosed)
            return Result.Failure<Guid>(Error.Conflict("PharmacyOrder.Closed", $"An order in status '{order.Status}' can no longer be clarified."));

        var prescriberId = await dbContext.MedicationOrders.AsNoTracking()
            .Where(o => o.Id == order.MedicationOrderId)
            .Select(o => (Guid?)o.PrescriberId)
            .FirstOrDefaultAsync(cancellationToken);

        var clarification = PrescriberClarification.Create(
            order.Id, order.OrderVersion, request.IssueType, request.Question, userId, clock.UtcNow, prescriberId);

        await unitOfWork.Repository<PrescriberClarification>().AddAsync(clarification, cancellationToken);
        clarification.RaiseRaised(order.PatientId);

        // An order waiting on the prescriber is not dispensable, and the queue has to say so.
        order.MarkAwaitingClarification(clock.UtcNow);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(clarification.Id);
    }
}

public sealed record AnswerClarificationCommand(Guid ClarificationId, string Response)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:verification:perform";

    public string EntityName => "PrescriberClarification";

    public string? EntityId => ClarificationId.ToString();
}

public sealed class AnswerClarificationCommandValidator : AbstractValidator<AnswerClarificationCommand>
{
    public AnswerClarificationCommandValidator()
    {
        RuleFor(x => x.ClarificationId).NotEmpty();
        RuleFor(x => x.Response).NotEmpty().MaximumLength(2000);
    }
}

public sealed class AnswerClarificationCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<AnswerClarificationCommand, Result>
{
    public async Task<Result> Handle(AnswerClarificationCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var clarification = await dbContext.PrescriberClarifications
            .FirstOrDefaultAsync(c => c.Id == request.ClarificationId, cancellationToken);

        if (clarification is null)
            return Result.Failure(Error.NotFound("Clarification.NotFound", "The requested clarification does not exist."));

        try
        {
            clarification.Answer(request.Response, userId, clock.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Clarification.NotOpen", ex.Message));
        }

        // Once nothing is outstanding the order goes back into review rather than straight to
        // preparation: the answer still has to be read by a pharmacist (spec §16).
        var stillOpen = await dbContext.PrescriberClarifications.AsNoTracking()
            .AnyAsync(c => c.PharmacyOrderId == clarification.PharmacyOrderId
                           && c.Id != clarification.Id
                           && c.Status == ClarificationStatus.Open, cancellationToken);

        var order = await dbContext.PharmacyOrders
            .FirstOrDefaultAsync(o => o.Id == clarification.PharmacyOrderId, cancellationToken);

        if (order is not null)
            clarification.RaiseResolved(order.PatientId);

        if (!stillOpen && order is { Status: PharmacyOrderStatus.WaitingForClarification })
            order.MarkUnderReview(clock.UtcNow);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed record GetOpenClarificationsQuery(Guid? PharmacyOrderId = null)
    : IQuery<Result<IReadOnlyList<PrescriberClarificationDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:verification:read";
}

public sealed class GetOpenClarificationsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetOpenClarificationsQuery, Result<IReadOnlyList<PrescriberClarificationDto>>>
{
    public async Task<Result<IReadOnlyList<PrescriberClarificationDto>>> Handle(
        GetOpenClarificationsQuery request, CancellationToken cancellationToken)
    {
        var rows = await VerificationReader.ClarificationsAsync(
            dbContext, request.PharmacyOrderId, openOnly: true, cancellationToken);

        return Result.Success<IReadOnlyList<PrescriberClarificationDto>>(rows);
    }
}
