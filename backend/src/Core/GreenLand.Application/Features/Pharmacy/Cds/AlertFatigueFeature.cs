using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Pharmacy.Analytics;
using GreenLand.Application.Features.Pharmacy.Orders;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Cds;

// ---- Alert fatigue (spec §17; HIS-123) -------------------------------------------------------------
//
// HIS-087 made severity and interruptiveness configurable. Nothing measured whether the loud rules
// were earning it. This does, and the whole design turns on one distinction:
//
//   A RULE WITH NO DATA IS NOT A RULE NOBODY MINDS.
//
// Eight of the twelve CdsRuleKind values have no ClinicalAlertType at all, so no EMR alert of those
// kinds is ever raised. Built naively on alert data alone, the first thing this feature would
// recommend is demoting the Renal, Pregnancy, Controlled and LookAlike checks -- on no evidence
// whatsoever, because none can exist. Every kind is therefore reported with an explicit "no data"
// state, distinct from a measured 0%, and a proposal is impossible for one.

/// <summary>
/// Which EMR alert types each CDS rule kind corresponds to (spec §17; HIS-123).
///
/// <para>
/// <b>There is no foreign key between the two sides and there deliberately is not one</b> —
/// <see cref="CdsRule"/> governs presentation and insists the clinical content stays the EMR's. This
/// map is the join, written down in one place so it can be argued with, and the <b>eight kinds with
/// no alert type are named rather than left to be inferred from a missing dictionary entry</b>.
/// </para>
/// </summary>
public static class CdsAlertTypeMap
{
    private static readonly Dictionary<CdsRuleKind, ClinicalAlertType[]> Mapped = new()
    {
        [CdsRuleKind.Allergy] = [ClinicalAlertType.AllergyWarning, ClinicalAlertType.AllergyCrossReactivity],
        [CdsRuleKind.Interaction] = [ClinicalAlertType.DrugInteraction],

        // Both duplicate alerts belong to the one duplicate-therapy rule: the same medicine twice
        // and two medicines of one class are the same governance decision about how loudly to warn.
        [CdsRuleKind.DuplicateTherapy] = [ClinicalAlertType.DuplicateOrder, ClinicalAlertType.DuplicateTherapeuticClass],
        [CdsRuleKind.DoseRange] = [ClinicalAlertType.DoseOutOfRange],
    };

    /// <summary>
    /// The eight kinds the EMR raises no alert for. Named explicitly, because "not in the dictionary"
    /// and "we forgot" look identical to the next reader, and the difference decides whether a
    /// governance screen may propose demoting them.
    /// </summary>
    public static readonly IReadOnlySet<CdsRuleKind> WithoutAlertStream = new HashSet<CdsRuleKind>
    {
        CdsRuleKind.Renal,
        CdsRuleKind.Age,
        CdsRuleKind.Pregnancy,
        CdsRuleKind.Route,
        CdsRuleKind.Monitoring,
        CdsRuleKind.Formulary,
        CdsRuleKind.Controlled,
        CdsRuleKind.LookAlike,
    };

    /// <summary>
    /// The EMR alert types that <b>no pharmacy rule kind governs</b> (HIS-175). Named for the same reason
    /// <see cref="WithoutAlertStream"/> is: "absent from the dictionary" and "nobody classified it" look
    /// identical, and here the difference decides whether a pharmacist's overrides are counted against the
    /// right rule or the wrong one.
    ///
    /// <para>
    /// <b><see cref="ClinicalAlertType.HighAlertMedication"/> is not mapped on purpose, and mapping it to
    /// any existing kind would be a misattribution.</b> The EMR's prescribing preflight raises it from
    /// <c>MedicationDefinition.IsHighAlert</c>; pharmacy's rule catalogue has no high-alert kind, and the
    /// nearest candidates are about something else — <see cref="CdsRuleKind.Controlled"/> is narcotics
    /// custody, <see cref="CdsRuleKind.LookAlike"/> is confusable names, <see cref="CdsRuleKind.Monitoring"/>
    /// is required follow-up. Attributing high-alert overrides to one of those would let the governance
    /// screen propose demoting <em>that</em> rule on evidence about insulin.
    /// </para>
    ///
    /// <para>
    /// The right answer is a <c>CdsRuleKind.HighAlert</c> of its own — an enum member, a default severity in
    /// the governed catalogue, i18n in both languages, the frontend's union and possibly stored rule rows.
    /// That is a task rather than a line, and until it lands this set is what keeps the omission visible.
    /// </para>
    /// </summary>
    public static readonly IReadOnlySet<ClinicalAlertType> WithoutRuleKind = new HashSet<ClinicalAlertType>
    {
        ClinicalAlertType.HighAlertMedication,
    };

    public static IReadOnlyList<ClinicalAlertType> For(CdsRuleKind kind) =>
        Mapped.TryGetValue(kind, out var types) ? types : [];

    /// <summary>Whether any pharmacy rule kind claims this EMR alert type's overrides.</summary>
    public static bool HasRuleKind(ClinicalAlertType type) => Mapped.Values.Any(types => types.Contains(type));

    /// <summary>Whether coded override reasons can exist for this kind at all.</summary>
    public static bool HasAlertStream(CdsRuleKind kind) => Mapped.ContainsKey(kind);
}

/// <summary>The alert-fatigue arithmetic (spec §17; HIS-123), as pure functions.</summary>
public static class AlertFatigueRules
{
    /// <summary>Overrides past this share of fires make a rule a demotion candidate.</summary>
    public const decimal DefaultOverrideRateThreshold = 80m;

    /// <summary>
    /// And it has to have fired this many times first. A rule overridden two times out of two is
    /// 100% overridden and means nothing; a threshold with no minimum volume turns noise into a
    /// safety change.
    /// </summary>
    public const int DefaultMinimumFires = 20;

    /// <summary>Overrides as a share of fires, 0–100. Null when nothing fired — never 0.</summary>
    public static decimal? OverrideRate(int fireCount, int overriddenCount) =>
        fireCount <= 0 ? null : decimal.Round(overriddenCount / (decimal)fireCount * 100m, 1);

    /// <summary>
    /// Whether the evidence supports proposing that this rule be made quieter.
    ///
    /// <para>
    /// <b>Never true without data.</b> That is the guarantee this whole feature rests on: a rule
    /// nothing has fired cannot be demoted, however the thresholds are configured.
    /// </para>
    /// </summary>
    public static bool ShouldProposeDemotion(int fireCount, int overriddenCount, decimal threshold, int minimumFires)
    {
        if (fireCount < Math.Max(minimumFires, 1))
            return false;

        return OverrideRate(fireCount, overriddenCount) is { } rate && rate >= threshold;
    }
}

// ---- DTOs -------------------------------------------------------------------------------------------

public sealed record OverrideReasonShareDto(Guid? ReasonItemId, string ReasonName, int Count, decimal Share);

/// <summary>
/// One CDS rule kind's fatigue picture (spec §17; HIS-123).
///
/// <para>
/// <b>Severity here is <see cref="VerificationIssueSeverity"/>, the four-value pharmacy scale</b>, not
/// the EMR's three-value <c>ClinicalAlertSeverity</c>. The two are graded differently and do not map
/// cleanly; this report groups by the scale the rule is actually configured in, because that is the
/// scale a demotion would change.
/// </para>
/// </summary>
public sealed record RuleFatigueRowDto(
    CdsRuleKind Kind,
    Guid? CdsRuleId,
    int? CdsRuleVersion,
    VerificationIssueSeverity Severity,
    bool IsInterruptive,
    int FireCount,
    int OverriddenCount,
    decimal? OverrideRate,
    bool HasData,
    bool HasAlertStream,
    IReadOnlyList<OverrideReasonShareDto> OverrideReasons,
    decimal? TopReasonShare,
    bool ProposesDemotion,
    string Explanation);

public sealed record AlertFatigueReportDto(
    DateOnly FromDate,
    DateOnly ToDate,
    decimal OverrideRateThreshold,
    int MinimumFires,
    int RulesWithData,
    int RulesWithoutData,
    int DemotionCandidates,
    IReadOnlyList<RuleFatigueRowDto> Rows);

// ---- The rollup -------------------------------------------------------------------------------------

public sealed record AlertFatigueReportQuery(
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    decimal? OverrideRateThreshold = null,
    int? MinimumFires = null)
    : IQuery<Result<AlertFatigueReportDto>>, IRequirePermission, IPharmacyFacilityScopedQuery
{
    public string PermissionCode => "pharmacy:cds:read";

    /// <summary>
    /// Set by <c>FacilityScopeBehavior</c> for a restricted caller; a test may set it directly.
    ///
    /// <para>
    /// It is a settable property rather than a constructor parameter on purpose: the behaviour
    /// corrects it in place before the request reaches the handler, so a caller cannot ask for a
    /// facility they do not hold. Override rates are governance evidence about how one site's
    /// pharmacists work, and there is no reason for another site to read them by default.
    /// </para>
    /// </summary>
    public Guid? FacilityId { get; set; }
}

public sealed class AlertFatigueReportQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<AlertFatigueReportQuery, Result<AlertFatigueReportDto>>
{
    public async Task<Result<AlertFatigueReportDto>> Handle(
        AlertFatigueReportQuery request, CancellationToken cancellationToken)
    {
        var to = request.ToDate ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var from = request.FromDate ?? to.AddDays(-90);

        if (to < from)
        {
            return Result.Failure<AlertFatigueReportDto>(Error.Validation(
                "AlertFatigue.BadPeriod", "The end of the period cannot precede its start."));
        }

        var window = new DateWindow(from, to);
        var threshold = request.OverrideRateThreshold ?? AlertFatigueRules.DefaultOverrideRateThreshold;
        var minimumFires = request.MinimumFires ?? AlertFatigueRules.DefaultMinimumFires;

        // Fires and overrides come from the PHARMACY side: VerificationRuleEvaluation already records
        // every rule that judged a signature, with WasOverridden, the CdsRule row and the catalogue
        // version in force (HIS-087). That covers all twelve kinds, which no alert-derived count can.
        var evaluations = await dbContext.VerificationRuleEvaluations.AsNoTracking()
            .Select(e => new
            {
                e.Kind,
                e.CdsRuleId,
                e.CdsRuleVersion,
                e.Severity,
                e.WasInterruptive,
                e.WasOverridden,
                VerifiedAt = dbContext.PharmacyVerifications.Where(v => v.Id == e.PharmacyVerificationId)
                    .Select(v => (DateTimeOffset?)v.VerifiedAt)
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        // Materialised before the window test: SQLite cannot compare a DateTimeOffset.
        var inWindow = evaluations
            .Where(e => e.VerifiedAt is { } verifiedAt && window.Contains(verifiedAt))
            .ToList();

        // The coded override reasons are the EMR's -- ClinicalAlert.OverrideReasonItemId -- and there
        // is no second pharmacy-side override record, deliberately. They exist only for the four
        // kinds that have an alert stream.
        var reasons = await ReadOverrideReasonsAsync(dbContext, window, cancellationToken);

        var rules = await dbContext.CdsRules.AsNoTracking()
            .Where(r => r.IsActive && (r.FacilityId == null || r.FacilityId == request.FacilityId))
            .Select(r => new { r.Id, r.Kind, r.Version, r.Severity, r.IsInterruptive, r.FacilityId })
            .ToListAsync(cancellationToken);

        var rows = new List<RuleFatigueRowDto>();

        // EVERY kind gets a row, including the ones with nothing behind them. A kind that is simply
        // absent from the table reads as "fine"; a kind that says "no data" reads as what it is.
        foreach (var kind in Enum.GetValues<CdsRuleKind>())
        {
            var forKind = inWindow.Where(e => e.Kind == kind).ToList();
            var fireCount = forKind.Count;
            var overriddenCount = forKind.Count(e => e.WasOverridden);

            // The facility rule wins over the enterprise one, the same precedence the resolver uses.
            var rule = rules.FirstOrDefault(r => r.Kind == kind && r.FacilityId == request.FacilityId)
                       ?? rules.FirstOrDefault(r => r.Kind == kind && r.FacilityId == null);

            // Attributed to the version the overrides were actually made against, not to whatever is
            // current: a verification from last month stays explicable against last month's rule.
            var observedVersion = forKind
                .Select(e => e.CdsRuleVersion)
                .OfType<int>()
                .DefaultIfEmpty()
                .Max();

            var severity = forKind.Count > 0 ? forKind[0].Severity : rule?.Severity ?? VerificationIssueSeverity.Informational;
            var interruptive = forKind.Count > 0 ? forKind[0].WasInterruptive : rule?.IsInterruptive ?? false;

            var hasData = fireCount > 0;
            var hasAlertStream = CdsAlertTypeMap.HasAlertStream(kind);

            var kindReasons = hasAlertStream
                ? reasons.TryGetValue(kind, out var forThisKind) ? forThisKind : []
                : [];

            rows.Add(new RuleFatigueRowDto(
                kind,
                rule?.Id,
                observedVersion == 0 ? rule?.Version : observedVersion,
                severity,
                interruptive,
                fireCount,
                overriddenCount,
                AlertFatigueRules.OverrideRate(fireCount, overriddenCount),
                hasData,
                hasAlertStream,
                kindReasons,
                kindReasons.Count == 0 ? null : kindReasons[0].Share,
                AlertFatigueRules.ShouldProposeDemotion(fireCount, overriddenCount, threshold, minimumFires),
                Explain(kind, fireCount, overriddenCount, threshold, minimumFires, hasAlertStream)));
        }

        return Result.Success(new AlertFatigueReportDto(
            from,
            to,
            threshold,
            minimumFires,
            rows.Count(r => r.HasData),
            rows.Count(r => !r.HasData),
            rows.Count(r => r.ProposesDemotion),
            rows.OrderByDescending(r => r.ProposesDemotion)
                .ThenByDescending(r => r.OverrideRate ?? -1m)
                .ThenBy(r => r.Kind)
                .ToList()));
    }

    /// <summary>
    /// The coded override reasons per rule kind, read from the EMR's alerts. No second pharmacy-side
    /// override record exists and none is created here: <see cref="ClinicalAlert"/> already carries
    /// the coded reason, and duplicating it would guarantee the two disagree eventually.
    /// </summary>
    private static async Task<Dictionary<CdsRuleKind, List<OverrideReasonShareDto>>> ReadOverrideReasonsAsync(
        IApplicationDbContext dbContext, DateWindow window, CancellationToken cancellationToken)
    {
        var overrides = await dbContext.ClinicalAlerts.AsNoTracking()
            .Where(a => a.Status == ClinicalAlertStatus.Overridden && a.OverriddenAt != null)
            .Select(a => new { a.AlertType, a.OverriddenAt, a.OverrideReasonItemId })
            .ToListAsync(cancellationToken);

        var inWindow = overrides
            .Where(a => a.OverriddenAt is { } overriddenAt && window.Contains(overriddenAt))
            .ToList();

        if (inWindow.Count == 0)
            return [];

        var reasonIds = inWindow.Select(a => a.OverrideReasonItemId).OfType<Guid>().Distinct().ToList();

        var reasonNames = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .Where(i => reasonIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.NameEn, cancellationToken);

        var byKind = new Dictionary<CdsRuleKind, List<OverrideReasonShareDto>>();

        foreach (var kind in Enum.GetValues<CdsRuleKind>())
        {
            var types = CdsAlertTypeMap.For(kind);

            if (types.Count == 0)
                continue;

            var forKind = inWindow.Where(a => types.Contains(a.AlertType)).ToList();

            if (forKind.Count == 0)
                continue;

            byKind[kind] = forKind
                .GroupBy(a => a.OverrideReasonItemId)
                .Select(g => new OverrideReasonShareDto(
                    g.Key,
                    // An override with no coded reason is its own answer, and a common one: it says
                    // the reason catalogue does not cover why people are dismissing this rule.
                    g.Key is { } id ? reasonNames.GetValueOrDefault(id) ?? string.Empty : "Uncoded",
                    g.Count(),
                    decimal.Round(g.Count() / (decimal)forKind.Count * 100m, 1)))
                .OrderByDescending(r => r.Count)
                .ToList();
        }

        return byKind;
    }

    private static string Explain(
        CdsRuleKind kind, int fireCount, int overriddenCount, decimal threshold, int minimumFires, bool hasAlertStream)
    {
        if (fireCount == 0)
        {
            return hasAlertStream
                ? "No data: this rule did not judge any verification in the period. That is not the same as nobody minding it."
                : $"No data: the EMR raises no alert for {kind}, so an override rate for it cannot exist. Not a measured zero.";
        }

        var rate = AlertFatigueRules.OverrideRate(fireCount, overriddenCount)!.Value;

        if (fireCount < minimumFires)
            return $"Fired {fireCount} time(s), below the {minimumFires} needed before a rate means anything.";

        return rate >= threshold
            ? $"Overridden {rate}% of {fireCount} fires, at or past the {threshold}% threshold."
            : $"Overridden {rate}% of {fireCount} fires, under the {threshold}% threshold.";
    }
}

// ---- The governed proposal --------------------------------------------------------------------------

public sealed record CdsDemotionProposalDto(
    Guid Id,
    CdsRuleKind Kind,
    Guid? CdsRuleId,
    int? CdsRuleVersion,
    VerificationIssueSeverity ObservedSeverity,
    bool ObservedInterruptive,
    VerificationIssueSeverity ProposedSeverity,
    bool ProposedInterruptive,
    DateOnly FromDate,
    DateOnly ToDate,
    int FireCount,
    int OverriddenCount,
    decimal OverrideRate,
    decimal? TopReasonShare,
    CdsDemotionProposalStatus Status,
    Guid ProposedByUserId,
    string ProposedByName,
    DateTimeOffset ProposedAt,
    Guid? DecidedByUserId,
    string? DecidedByName,
    DateTimeOffset? DecidedAt,
    string? DecisionNotes,
    Guid? ResultingCdsRuleId);

/// <summary>
/// Raises a demotion proposal from the measured evidence (spec §17; HIS-123).
///
/// <para>
/// The evidence is re-measured here rather than taken from the caller: a proposal whose numbers came
/// from a form is a proposal whose numbers can be typed, and the whole point of this record is that
/// somebody can check them later.
/// </para>
/// </summary>
[CrossFacilityByDesign(
    "FacilityId names the facility this record is written FOR, not a filter on a read. Scoping it would silently redirect the write to the caller's own site rather than narrow a result set, which is a different and worse failure than over-disclosure. Who may write for another facility is answered by the permission on this request.")]
public sealed record ProposeCdsDemotionCommand(
    CdsRuleKind Kind,
    VerificationIssueSeverity ProposedSeverity,
    bool ProposedInterruptive,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    Guid? FacilityId = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:cds:govern";

    public string EntityName => "CdsDemotionProposal";

    public string? EntityId => null;

    public string? Summary => $"Propose {Kind} be presented as {ProposedSeverity}, interruptive: {ProposedInterruptive}";
}

public sealed class ProposeCdsDemotionCommandHandler(
    ISender sender, IApplicationDbContext dbContext, IUnitOfWork unitOfWork,
    ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<ProposeCdsDemotionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ProposeCdsDemotionCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var report = await sender.Send(
            new AlertFatigueReportQuery(request.FromDate, request.ToDate) { FacilityId = request.FacilityId },
            cancellationToken);

        if (report.IsFailure)
            return Result.Failure<Guid>(report.FirstError);

        var row = report.Value.Rows.FirstOrDefault(r => r.Kind == request.Kind);

        if (row is null)
            return Result.Failure<Guid>(Error.NotFound("CdsRule.NotFound", "That rule kind does not exist."));

        // The guarantee this feature rests on, enforced before the entity is even asked: a rule with
        // no data is not a rule nobody minds. The entity refuses it too, so the rule does not live
        // only in this handler.
        if (!row.HasData)
        {
            return Result.Failure<Guid>(Error.Validation(
                "CdsDemotion.NoEvidence",
                row.HasAlertStream
                    ? "This rule did not judge any verification in the period, so there is no evidence to demote it on."
                    : $"The EMR raises no alert for {request.Kind}, so an override rate for it cannot exist. Absence of data is not evidence of no harm."));
        }

        if (await dbContext.CdsDemotionProposals.AsNoTracking()
                .AnyAsync(p => p.Kind == request.Kind && p.Status == CdsDemotionProposalStatus.Proposed, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Conflict(
                "CdsDemotion.AlreadyProposed", "This rule already has an open proposal. Decide that one first."));
        }

        CdsDemotionProposal proposal;

        try
        {
            proposal = CdsDemotionProposal.Raise(
                request.Kind,
                row.Severity,
                row.IsInterruptive,
                request.ProposedSeverity,
                request.ProposedInterruptive,
                report.Value.FromDate,
                report.Value.ToDate,
                row.FireCount,
                row.OverriddenCount,
                row.OverrideRate ?? 0m,
                userId,
                clock.UtcNow,
                row.CdsRuleId,
                row.CdsRuleVersion,
                row.TopReasonShare,
                row.OverrideReasons.Count == 0 ? null : row.OverrideReasons[0].ReasonItemId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("CdsDemotion.Invalid", ex.Message));
        }

        dbContext.CdsDemotionProposals.Add(proposal);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(proposal.Id);
    }
}

/// <summary>
/// Accepts or declines a proposal (spec §17; HIS-123). Accepting carries the change out through the
/// ordinary <c>SaveCdsRuleCommand</c> path, so the rule gains a new version like any other governed
/// change rather than being edited behind the catalogue's back.
/// </summary>
public sealed record DecideCdsDemotionCommand(Guid Id, bool Accept, string Notes)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:cds:govern";

    public string EntityName => "CdsDemotionProposal";

    public string? EntityId => Id.ToString();

    public string? Summary => Accept ? "Demotion accepted" : "Demotion declined";
}

public sealed class DecideCdsDemotionCommandValidator : AbstractValidator<DecideCdsDemotionCommand>
{
    public DecideCdsDemotionCommandValidator()
    {
        RuleFor(x => x.Notes).NotEmpty().MaximumLength(2000)
            .WithMessage("A decision on a safety rule is recorded with its reason.");
    }
}

public sealed class DecideCdsDemotionCommandHandler(
    ISender sender, IApplicationDbContext dbContext, IUnitOfWork unitOfWork,
    ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<DecideCdsDemotionCommand, Result>
{
    public async Task<Result> Handle(DecideCdsDemotionCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var proposal = await dbContext.CdsDemotionProposals.FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);

        if (proposal is null)
            return Result.Failure(Error.NotFound("CdsDemotion.NotFound", "That proposal no longer exists."));

        try
        {
            if (!request.Accept)
            {
                proposal.Decline(userId, clock.UtcNow, request.Notes);
                await unitOfWork.SaveChangesAsync(cancellationToken);

                return Result.Success();
            }

            // Through the governed path, not around it: the catalogue decides how a version is cut,
            // and a demotion recorded here but applied directly would leave the two disagreeing.
            var saved = await sender.Send(
                new SaveCdsRuleCommand(
                    proposal.Kind,
                    proposal.ProposedSeverity,
                    proposal.ProposedInterruptive,
                    Notes: $"Demoted on measured override evidence: {proposal.OverrideRate}% of {proposal.FireCount} fires."),
                cancellationToken);

            if (saved.IsFailure)
                return Result.Failure(saved.FirstError);

            proposal.Accept(userId, clock.UtcNow, saved.Value, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("CdsDemotion.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("CdsDemotion.AlreadyDecided", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed record CdsDemotionProposalsQuery(bool OpenOnly = false)
    : IQuery<Result<IReadOnlyList<CdsDemotionProposalDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:cds:read";
}

public sealed class CdsDemotionProposalsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<CdsDemotionProposalsQuery, Result<IReadOnlyList<CdsDemotionProposalDto>>>
{
    public async Task<Result<IReadOnlyList<CdsDemotionProposalDto>>> Handle(
        CdsDemotionProposalsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.CdsDemotionProposals.AsNoTracking().AsQueryable();

        if (request.OpenOnly)
            query = query.Where(p => p.Status == CdsDemotionProposalStatus.Proposed);

        var rows = await query.ToListAsync(cancellationToken);

        if (rows.Count == 0)
            return Result.Success<IReadOnlyList<CdsDemotionProposalDto>>([]);

        var userIds = rows.Select(p => p.ProposedByUserId)
            .Concat(rows.Select(p => p.DecidedByUserId).OfType<Guid>())
            .Distinct()
            .ToList();

        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => $"{u.Name.FirstName} {u.Name.LastName}".Trim(), cancellationToken);

        // Materialised before ordering: SQLite cannot order by a DateTimeOffset.
        var dtos = rows
            .OrderByDescending(p => p.ProposedAt)
            .Select(p => new CdsDemotionProposalDto(
                p.Id,
                p.Kind,
                p.CdsRuleId,
                p.CdsRuleVersion,
                p.ObservedSeverity,
                p.ObservedInterruptive,
                p.ProposedSeverity,
                p.ProposedInterruptive,
                p.FromDate,
                p.ToDate,
                p.FireCount,
                p.OverriddenCount,
                p.OverrideRate,
                p.TopReasonShare,
                p.Status,
                p.ProposedByUserId,
                users.GetValueOrDefault(p.ProposedByUserId) ?? string.Empty,
                p.ProposedAt,
                p.DecidedByUserId,
                p.DecidedByUserId is { } decided ? users.GetValueOrDefault(decided) : null,
                p.DecidedAt,
                p.DecisionNotes,
                p.ResultingCdsRuleId))
            .ToList();

        return Result.Success<IReadOnlyList<CdsDemotionProposalDto>>(dtos);
    }
}
