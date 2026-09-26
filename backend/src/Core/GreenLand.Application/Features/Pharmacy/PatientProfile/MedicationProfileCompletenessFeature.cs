using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Pharmacy.Governance;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.PatientProfile;

// ---- The correction rule, published so the next reader copies it instead of inventing a second one ----

/// <summary>
/// One eMAR row, flattened for the collapse below.
/// </summary>
/// <param name="RecordedAt">
/// When the row was <b>written</b> (the audit <c>CreatedAt</c>). This is what orders corrections, and
/// it is deliberately not <c>AdministeredAt</c>: a correction very often back-dates the administration
/// time, which is the whole reason it was raised, so ordering by <c>AdministeredAt</c> would make the
/// wrong row win exactly when it matters most.
/// </param>
public sealed record AdministrationFact(
    Guid Id,
    Guid MedicationOrderId,
    string MedicationName,
    string? Dose,
    string? Route,
    DateTimeOffset ScheduledAt,
    DateTimeOffset? AdministeredAt,
    Guid? AdministeredBy,
    MedicationAdministrationStatus Status,
    string? NotGivenReason,
    DateTimeOffset RecordedAt,
    /// <summary>The row this one corrects, when it says so (HIS-160). Null for originals and for every
    /// row written before that column existed.</summary>
    Guid? CorrectsAdministrationId = null);

/// <summary>One administration event: the row that counts, and the rows it superseded.</summary>
public sealed record AdministrationEvent(AdministrationFact Effective, IReadOnlyList<AdministrationFact> Superseded)
{
    public bool WasCorrected => Superseded.Count > 0;
}

/// <summary>
/// How a corrected administration is identified (HIS-127), and why anything that counts eMAR rows
/// naively is wrong.
///
/// <para>
/// <b>The invariant:</b> <see cref="MedicationAdministration"/> never rewrites a recorded outcome --
/// its own <c>EnsurePending</c> throws once a row has one. A correction is therefore a <b>new row</b>,
/// and a dose that was held and then given exists twice.
/// </para>
///
/// <para>
/// <b>How the correction is identified, since HIS-160: the link first, the slot only as a fallback.</b>
/// <see cref="MedicationAdministration.CorrectsAdministrationId"/> now exists and mirrors
/// <see cref="LaboratoryResult.CorrectsResultId"/>, so a correction written through
/// <c>CreateCorrection</c> <b>says</b> what it corrects and is followed by a pointer, transitively —
/// a correction of a correction resolves to the same root.
/// </para>
///
/// <para>
/// <b>The inference is kept for rows that carry no link</b>, which is every row written before HIS-160.
/// Those are still identified by the pair <c>(MedicationOrderId, ScheduledAt)</c> — the scheduled dose
/// slot both rows are about. Nothing in the schema enforces that pair as unique, which is precisely how
/// the second row was representable in the first place. Within a group the <b>latest row that carries an
/// outcome</b> wins; if none has an outcome yet the slot is simply still scheduled.
/// </para>
///
/// <para>
/// <b>The trade the inference makes, now confined to unlinked rows:</b> two genuinely separate doses
/// scheduled at the identical instant on the same order are collapsed into one. That remains the
/// deliberate choice for historical data — a schedule that books one order twice at the same second is
/// not a thing the eMAR produces, whereas corrections are routine, and over-counting doses in a
/// medication profile is the dangerous direction of the two errors. **Two such doses that each carry a
/// distinct link are no longer collapsed**, because they now say they are separate.
/// </para>
///
/// <para>
/// The ordering rule is unchanged and must stay so: the latest row is the latest by <b>audit
/// <c>CreatedAt</c></b>, deliberately not by <c>AdministeredAt</c>, because a correction very often
/// back-dates the administration time — which is usually why it was raised.
/// </para>
/// </summary>
public static class AdministrationCorrections
{
    public static IReadOnlyList<AdministrationEvent> Collapse(IEnumerable<AdministrationFact> rows)
    {
        var all = rows as IReadOnlyList<AdministrationFact> ?? rows.ToList();
        var byId = all.ToDictionary(r => r.Id);

        // A row that says what it corrects is grouped with what it corrects, following the chain to its
        // root; a row that says nothing falls back to its dose slot. The visited set is not paranoia --
        // a cycle would otherwise hang the medication profile, and nothing in the schema prevents one.
        object KeyOf(AdministrationFact row)
        {
            var current = row;
            var visited = new HashSet<Guid> { current.Id };

            while (current.CorrectsAdministrationId is { } parentId
                   && byId.TryGetValue(parentId, out var parent)
                   && visited.Add(parentId))
            {
                current = parent;
            }

            return current.CorrectsAdministrationId is null
                ? (current.MedicationOrderId, current.ScheduledAt)
                : current.Id;
        }

        return all.GroupBy(KeyOf)
            .Select(slot =>
            {
                var newestFirst = slot
                    .OrderByDescending(r => r.RecordedAt)
                    .ThenByDescending(r => r.Id)
                    .ToList();

                // The latest row that actually says what happened. A correction raised but not yet
                // recorded must not blank out the outcome the chart already holds.
                var effective = newestFirst.FirstOrDefault(r => r.Status != MedicationAdministrationStatus.Scheduled)
                                ?? newestFirst[0];

                return new AdministrationEvent(effective, newestFirst.Where(r => r.Id != effective.Id).ToList());
            })
            .OrderByDescending(e => e.Effective.ScheduledAt)
            .ToList();
    }

    /// <summary>Doses actually given -- counted from the effective rows, never from the row count.</summary>
    public static int DosesGiven(IEnumerable<AdministrationEvent> events) =>
        events.Count(e => e.Effective.Status == MedicationAdministrationStatus.Given);
}

// ---- Provenance ------------------------------------------------------------------------------

/// <summary>
/// Where a figure came from and how old it is -- the thing §18 says every figure on the profile must
/// carry. <paramref name="AgeDays"/> is null when the figure carries no timestamp at all, which is a
/// different statement from "it is new".
/// </summary>
public sealed record ProvenanceDto(
    string Source,
    string? RecordedBy,
    DateTimeOffset? RecordedAt,
    int? AgeDays,
    bool IsUnverified = false);

// ---- Section DTOs ----------------------------------------------------------------------------

public sealed record ProfileMedicationDto(
    Guid MedicationOrderId,
    string MedicationName,
    string Dose,
    string Route,
    string Frequency,
    MedicationSource MedicationSource,
    MedicationOrderStatus Status,
    DateOnly StartDate,
    DateOnly? EndDate,
    ProvenanceDto Provenance);

public sealed record ProfileAllergyDto(
    Guid Id,
    string Allergen,
    string Category,
    string Severity,
    string Criticality,
    string VerificationStatus,
    string ReactionDescription,
    ProvenanceDto Provenance);

public sealed record ProfileLabDto(
    Guid Id,
    string TestName,
    decimal? NumericResult,
    string? TextResult,
    string? Unit,
    string? ReferenceRange,
    bool AbnormalFlag,
    bool CriticalFlag,
    string Status,
    /// <summary>This row IS the correction of an earlier result, which the laboratory linked explicitly.</summary>
    bool SupersedesAnEarlierResult,
    ProvenanceDto Provenance);

public sealed record ProfileAdministrationHistoryDto(
    Guid Id,
    string Status,
    DateTimeOffset? AdministeredAt,
    DateTimeOffset RecordedAt,
    string? NotGivenReason);

public sealed record ProfileAdministrationDto(
    Guid Id,
    Guid MedicationOrderId,
    string MedicationName,
    string? Dose,
    string? Route,
    DateTimeOffset ScheduledAt,
    DateTimeOffset? AdministeredAt,
    string Status,
    string? NotGivenReason,
    bool WasCorrected,
    IReadOnlyList<ProfileAdministrationHistoryDto> CorrectionHistory,
    ProvenanceDto Provenance);

/// <summary>Something the profile cannot show because nobody recorded it. Named, not silently absent.</summary>
public sealed record ProfileGapDto(string Section, string Message);

/// <param name="DosesGiven">Counted from collapsed events. Never the row count -- see <see cref="AdministrationCorrections"/>.</param>
/// <param name="AdministrationRowsRead">The raw eMAR row count. Shown beside <paramref name="DosesGiven"/> so the difference is visible rather than hidden.</param>
public sealed record MedicationProfileCompletenessDto(
    Guid PatientId,
    Guid? EncounterId,
    DateTimeOffset? AdmittedAt,
    IReadOnlyList<ProfileMedicationDto> HomeMedications,
    IReadOnlyList<ProfileMedicationDto> CurrentMedications,
    IReadOnlyList<ProfileAllergyDto> Allergies,
    IReadOnlyList<ProfileLabDto> Labs,
    IReadOnlyList<ProfileAdministrationDto> Administrations,
    int DosesGiven,
    int AdministrationRowsRead,
    IReadOnlyList<ProfileGapDto> Gaps,
    DateTimeOffset GeneratedAt);

// ---- Completeness query -----------------------------------------------------------------------

/// <summary>
/// §18 medication profile completeness (HIS-127). HIS-065 built the pharmacy timeline; this is the
/// clinical half it never showed -- what the patient takes at home, what they are on now, what was
/// actually administered, their allergies and the labs a pharmacist leans on -- with every figure
/// carrying <see cref="ProvenanceDto"/>: where it came from, who recorded it and how old it is.
/// Reads only; no new tables and no migration.
/// </summary>
public sealed record GetMedicationProfileCompletenessQuery(Guid PatientId, Guid? EncounterId = null, int LabDays = 30)
    : IQuery<Result<MedicationProfileCompletenessDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:orders:read";

    /// <summary>How many rows of each section are read; the profile is a working view, not an archive.</summary>
    public const int SectionLimit = 200;
}

public sealed class GetMedicationProfileCompletenessQueryValidator : AbstractValidator<GetMedicationProfileCompletenessQuery>
{
    public GetMedicationProfileCompletenessQueryValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.LabDays).InclusiveBetween(1, 365);
    }
}

public sealed class GetMedicationProfileCompletenessQueryHandler(
    IApplicationDbContext dbContext, IDateTimeProvider clock, ICurrentUserService currentUser)
    : IRequestHandler<GetMedicationProfileCompletenessQuery, Result<MedicationProfileCompletenessDto>>
{
    public async Task<Result<MedicationProfileCompletenessDto>> Handle(
        GetMedicationProfileCompletenessQuery request, CancellationToken cancellationToken)
    {
        var exists = await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!exists)
            return Result.Failure<MedicationProfileCompletenessDto>(Error.NotFound("Patient.NotFound", "The patient does not exist."));

        var now = clock.UtcNow;

        // The same break-glass gate the HIS-065 profile goes through. A second read path into the
        // same patient record must not be a way around it (spec §47; HIS-099).
        if (currentUser.UserId is { } readerId
            && await BreakGlassGate.CheckAsync(dbContext, readerId, request.PatientId, now, cancellationToken) is { } breakGlass)
        {
            return Result.Failure<MedicationProfileCompletenessDto>(breakGlass);
        }

        var encounter = await ProfileEncounterReader.ResolveAsync(dbContext, request.PatientId, request.EncounterId, cancellationToken);

        const int limit = GetMedicationProfileCompletenessQuery.SectionLimit;

        var medications = await MedicationOrderRow.ReadAsync(dbContext, request.PatientId, limit, cancellationToken);

        var home = medications
            .Where(o => o.Source == MedicationSource.Home)
            .Select(o => o.ToDto(now))
            .ToList();
        var current = medications
            .Where(o => o.Source != MedicationSource.Home
                        && o.Status is MedicationOrderStatus.Active or MedicationOrderStatus.OnHold)
            .Select(o => o.ToDto(now))
            .ToList();

        var allergies = await dbContext.Allergies.AsNoTracking()
            .Where(a => a.PatientId == request.PatientId)
            .OrderByDescending(a => a.Criticality)
            .Take(limit)
            .Select(a => new
            {
                a.Id, a.Allergen, a.Category, a.Severity, a.Criticality, a.VerificationStatus,
                a.ReactionDescription, a.Status, a.RecordedBy, a.RecordedAt,
                Recorder = dbContext.AppUsers.Where(u => u.Id == a.RecordedBy)
                    .Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var allergyDtos = allergies
            .Where(a => a.Status == AllergyStatus.Active)
            .Select(a => new ProfileAllergyDto(
                a.Id, a.Allergen, a.Category.ToString(), a.Severity.ToString(), a.Criticality.ToString(),
                a.VerificationStatus.ToString(), a.ReactionDescription,
                new ProvenanceDto(
                    "Allergy record",
                    a.Recorder,
                    a.RecordedAt,
                    AgeDays(now, a.RecordedAt),
                    // An unconfirmed allergy is shown, and shown as unconfirmed. Hiding it would be
                    // worse and promoting it to fact would be a lie.
                    a.VerificationStatus != AllergyVerificationStatus.Confirmed)))
            .ToList();

        var labFrom = now.AddDays(-request.LabDays);
        var labRows = await dbContext.LaboratoryResults.AsNoTracking()
            .Where(r => r.PatientId == request.PatientId)
            .OrderByDescending(r => r.Id)
            .Take(limit)
            .Select(r => new
            {
                r.Id, r.TestName, r.NumericResult, r.TextResult, r.Unit, r.ReferenceRange,
                r.AbnormalFlag, r.CriticalFlag, r.Status, r.ResultedAt, r.CollectedAt, r.CreatedAt,
                r.PerformingLaboratory, r.CorrectsResultId, r.VerifiedAt,
            })
            .ToListAsync(cancellationToken);

        // A lab result DOES link its correction, so it is followed rather than inferred -- the
        // opposite of the eMAR, and the reason the two sections are read differently.
        var correctedLabIds = labRows.Where(r => r.CorrectsResultId is not null)
            .Select(r => r.CorrectsResultId!.Value).ToHashSet();

        var labs = labRows
            .Where(r => r.Status is not (LaboratoryResultStatus.Cancelled or LaboratoryResultStatus.EnteredInError))
            .Where(r => !correctedLabIds.Contains(r.Id))
            .Where(r => (r.ResultedAt ?? r.CreatedAt) >= labFrom)
            .OrderByDescending(r => r.ResultedAt ?? r.CreatedAt)
            .Select(r => new ProfileLabDto(
                r.Id, r.TestName, r.NumericResult, r.TextResult, r.Unit, r.ReferenceRange,
                r.AbnormalFlag, r.CriticalFlag, r.Status.ToString(),
                r.CorrectsResultId is not null,
                new ProvenanceDto(
                    string.IsNullOrWhiteSpace(r.PerformingLaboratory) ? "Laboratory" : $"Laboratory ({r.PerformingLaboratory})",
                    null,
                    r.ResultedAt ?? r.CollectedAt ?? r.CreatedAt,
                    AgeDays(now, r.ResultedAt ?? r.CollectedAt ?? r.CreatedAt),
                    // Not yet verified by the laboratory: a number to read, not to dose from.
                    r.VerifiedAt is null)))
            .ToList();

        var administrationRows = await dbContext.MedicationAdministrations.AsNoTracking()
            .Where(a => a.PatientId == request.PatientId)
            // Ordered by Id here and by ScheduledAt in memory: SQLite cannot ORDER BY a
            // DateTimeOffset, and the collapse below has to sort these rows in memory anyway.
            .OrderByDescending(a => a.Id)
            .Take(limit)
            .Select(a => new
            {
                a.Id, a.MedicationOrderId, a.MedicationName, a.Dose, a.Route, a.ScheduledAt,
                a.AdministeredAt, a.AdministeredBy, a.Status, a.NotGivenReason, a.CreatedAt,
                a.CorrectsAdministrationId,
                Nurse = dbContext.AppUsers.Where(u => u.Id == a.AdministeredBy)
                    .Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var nurseById = administrationRows
            .Where(a => a.AdministeredBy is not null && a.Nurse is not null)
            .GroupBy(a => a.AdministeredBy!.Value)
            .ToDictionary(g => g.Key, g => g.First().Nurse!);

        var events = AdministrationCorrections.Collapse(administrationRows.Select(a => new AdministrationFact(
            a.Id, a.MedicationOrderId, a.MedicationName, a.Dose, a.Route, a.ScheduledAt,
            a.AdministeredAt, a.AdministeredBy, a.Status, a.NotGivenReason, a.CreatedAt,
            a.CorrectsAdministrationId)));

        var administrations = events.Select(e => new ProfileAdministrationDto(
            e.Effective.Id, e.Effective.MedicationOrderId, e.Effective.MedicationName, e.Effective.Dose, e.Effective.Route,
            e.Effective.ScheduledAt, e.Effective.AdministeredAt, e.Effective.Status.ToString(), e.Effective.NotGivenReason,
            e.WasCorrected,
            // The history a clinician asks for the moment the chart disagrees with what they remember.
            e.Superseded.Select(s => new ProfileAdministrationHistoryDto(
                s.Id, s.Status.ToString(), s.AdministeredAt, s.RecordedAt, s.NotGivenReason)).ToList(),
            new ProvenanceDto(
                e.WasCorrected ? "eMAR (corrected)" : "eMAR",
                e.Effective.AdministeredBy is { } nurseId ? nurseById.GetValueOrDefault(nurseId) : null,
                e.Effective.RecordedAt,
                AgeDays(now, e.Effective.RecordedAt)))).ToList();

        var gaps = new List<ProfileGapDto>();

        if (home.Count == 0)
            gaps.Add(new ProfileGapDto("HomeMedications", "No home medication list has been recorded for this patient."));

        if (allergyDtos.Count == 0)
        {
            gaps.Add(new ProfileGapDto("Allergies",
                allergies.Count == 0
                    ? "No allergy has ever been recorded. That is not the same as 'no known allergies'."
                    : "Every recorded allergy is inactive; nothing is currently on file."));
        }

        gaps.AddRange(allergyDtos
            .Where(a => a.Provenance.IsUnverified)
            .Select(a => new ProfileGapDto("Allergies", $"'{a.Allergen}' is recorded but not confirmed.")));

        if (labs.Count == 0)
            gaps.Add(new ProfileGapDto("Labs", $"No laboratory result in the last {request.LabDays} days."));

        if (current.Count > 0 && administrations.Count == 0)
            gaps.Add(new ProfileGapDto("Administrations", "The patient has active medication orders but nothing has been administered against them."));

        return Result.Success(new MedicationProfileCompletenessDto(
            request.PatientId,
            encounter?.Id,
            encounter?.StartedAt,
            home,
            current,
            allergyDtos,
            labs,
            administrations,
            AdministrationCorrections.DosesGiven(events),
            administrationRows.Count,
            gaps,
            now));
    }

    internal static int? AgeDays(DateTimeOffset now, DateTimeOffset? at) =>
        at is null ? null : (int)Math.Max(0, Math.Floor((now - at.Value).TotalDays));
}

// ---- What changed since admission ---------------------------------------------------------------

public enum MedicationChangeKind
{
    /// <summary>On at home, on now, and the dose, route and frequency all read the same.</summary>
    Continued = 1,

    /// <summary>On at home, nothing active now.</summary>
    Stopped = 2,

    /// <summary>On at home and on now, but the dose, route or frequency differs.</summary>
    Changed = 3,

    /// <summary>Not on the home list at all -- this admission started it.</summary>
    StartedInHospital = 4,

    /// <summary>On the home list and nobody has recorded a decision about it. A gap, not a change.</summary>
    NotReconciled = 5,
}

/// <param name="Discrepancy">Set when the recorded decision and what the chart actually shows do not agree. This is the row a pharmacist wants first.</param>
public sealed record MedicationChangeDto(
    string MedicationName,
    MedicationChangeKind Kind,
    ProfileMedicationDto? AtHome,
    ProfileMedicationDto? Now,
    MedicationReconciliationClassification? Decision,
    MedicationTransitionType? Transition,
    DateTimeOffset? DecidedAt,
    string? DecidedBy,
    string? DecisionNotes,
    bool DecisionWasAmended,
    string? Discrepancy);

public sealed record MedicationChangesSinceAdmissionDto(
    Guid PatientId,
    Guid EncounterId,
    DateTimeOffset AdmittedAt,
    IReadOnlyList<MedicationChangeDto> Changes,
    int UnreconciledCount,
    int DiscrepancyCount,
    DateTimeOffset GeneratedAt);

/// <summary>
/// §18's single "what changed since admission" view (HIS-127): the home list set beside what the
/// patient is on now, with the reconciliation decision that was actually recorded for each one.
///
/// <para>
/// The view reports two different things and never conflates them: <b>what the chart shows</b>
/// (derived from the orders) and <b>what somebody decided</b> (the reconciliation row). Where they
/// disagree -- continued at admission but no active order, stopped at admission but still running --
/// that is surfaced as a discrepancy rather than resolved by preferring one, because which of the two
/// is wrong is a clinical question and not one a query can answer.
/// </para>
/// </summary>
public sealed record GetMedicationChangesSinceAdmissionQuery(Guid PatientId, Guid? EncounterId = null)
    : IQuery<Result<MedicationChangesSinceAdmissionDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:orders:read";
}

public sealed class GetMedicationChangesSinceAdmissionQueryValidator : AbstractValidator<GetMedicationChangesSinceAdmissionQuery>
{
    public GetMedicationChangesSinceAdmissionQueryValidator() => RuleFor(x => x.PatientId).NotEmpty();
}

public sealed class GetMedicationChangesSinceAdmissionQueryHandler(
    IApplicationDbContext dbContext, IDateTimeProvider clock, ICurrentUserService currentUser)
    : IRequestHandler<GetMedicationChangesSinceAdmissionQuery, Result<MedicationChangesSinceAdmissionDto>>
{
    public async Task<Result<MedicationChangesSinceAdmissionDto>> Handle(
        GetMedicationChangesSinceAdmissionQuery request, CancellationToken cancellationToken)
    {
        var exists = await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!exists)
            return Result.Failure<MedicationChangesSinceAdmissionDto>(Error.NotFound("Patient.NotFound", "The patient does not exist."));

        var now = clock.UtcNow;

        if (currentUser.UserId is { } readerId
            && await BreakGlassGate.CheckAsync(dbContext, readerId, request.PatientId, now, cancellationToken) is { } breakGlass)
        {
            return Result.Failure<MedicationChangesSinceAdmissionDto>(breakGlass);
        }

        var encounter = await ProfileEncounterReader.ResolveAsync(dbContext, request.PatientId, request.EncounterId, cancellationToken);

        if (encounter is null)
        {
            return Result.Failure<MedicationChangesSinceAdmissionDto>(Error.Validation(
                "Patient.NoEncounter",
                "This patient has no encounter, so there is no admission to compare against."));
        }

        var orders = await MedicationOrderRow.ReadAsync(
            dbContext, request.PatientId, GetMedicationProfileCompletenessQuery.SectionLimit, cancellationToken);

        var homeOrders = orders.Where(o => o.Source == MedicationSource.Home).ToList();
        var currentOrders = orders
            .Where(o => o.Source != MedicationSource.Home
                        && o.Status is MedicationOrderStatus.Active or MedicationOrderStatus.OnHold)
            .ToList();

        // Reconciliation is create-only, so a later decision AMENDS an earlier one rather than
        // replacing it. Collapse to the latest per order, exactly as the eMAR is collapsed, and say
        // when an amendment happened so the earlier decision is not silently swallowed.
        var reconciliations = await dbContext.MedicationReconciliations.AsNoTracking()
            .Where(r => r.PatientId == request.PatientId && r.EncounterId == encounter.Id)
            .Select(r => new
            {
                r.Id, r.MedicationOrderId, r.TransitionType, r.Classification, r.Notes, r.PerformedAt, r.CreatedAt,
                Performer = dbContext.AppUsers.Where(u => u.Id == r.PerformedBy)
                    .Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var decisionByOrder = reconciliations
            .GroupBy(r => r.MedicationOrderId)
            .ToDictionary(
                g => g.Key,
                g => new
                {
                    Latest = g.OrderByDescending(r => r.PerformedAt).ThenByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id).First(),
                    Amended = g.Count() > 1,
                });

        // Matching runs in two passes and never mixes the keys: an exact definition match first,
        // because two products can share a name; then by normalised name for the home rows that
        // carry no definition, which is most of them -- a home list is usually typed, not coded.
        var unmatchedCurrent = currentOrders.ToList();
        var changes = new List<MedicationChangeDto>();

        foreach (var atHome in homeOrders)
        {
            var match = atHome.MedicationDefinitionId is { } definitionId
                ? unmatchedCurrent.FirstOrDefault(c => c.MedicationDefinitionId == definitionId)
                : null;

            match ??= unmatchedCurrent.FirstOrDefault(c => NameKey(c.MedicationName) == NameKey(atHome.MedicationName));

            if (match is not null)
                unmatchedCurrent.Remove(match);

            decisionByOrder.TryGetValue(atHome.Id, out var decision);

            var kind = decision is null && match is null
                ? MedicationChangeKind.NotReconciled
                : match is null
                    ? MedicationChangeKind.Stopped
                    : SameRegimen(atHome, match)
                        ? MedicationChangeKind.Continued
                        : MedicationChangeKind.Changed;

            // A home medication nobody decided about is a gap even when an order happens to exist:
            // the order might be a coincidence, and §43 wants the decision recorded.
            if (decision is null)
                kind = MedicationChangeKind.NotReconciled;

            changes.Add(new MedicationChangeDto(
                atHome.MedicationName,
                kind,
                atHome.ToDto(now),
                match?.ToDto(now),
                decision?.Latest.Classification,
                decision?.Latest.TransitionType,
                decision?.Latest.PerformedAt,
                decision?.Latest.Performer,
                decision?.Latest.Notes,
                decision?.Amended ?? false,
                Discrepancy(decision?.Latest.Classification, match is not null)));
        }

        changes.AddRange(unmatchedCurrent.Select(c => new MedicationChangeDto(
            c.MedicationName, MedicationChangeKind.StartedInHospital, null, c.ToDto(now),
            null, null, null, null, null, false, null)));

        var ordered = changes
            .OrderByDescending(c => c.Discrepancy is not null)
            .ThenBy(c => c.Kind)
            .ThenBy(c => c.MedicationName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return Result.Success(new MedicationChangesSinceAdmissionDto(
            request.PatientId,
            encounter.Id,
            encounter.StartedAt,
            ordered,
            ordered.Count(c => c.Kind == MedicationChangeKind.NotReconciled),
            ordered.Count(c => c.Discrepancy is not null),
            now));
    }

    /// <summary>
    /// Exact equality on the three fields that define the regimen. These are free-text strings and
    /// they are compared, never parsed: "5 mg" and "5mg" are reported as a change, which is a
    /// pharmacist reading two strings that differ -- the honest answer -- rather than a parser
    /// deciding they are the same dose and being wrong about a decimal point.
    /// </summary>
    private static bool SameRegimen(MedicationOrderRow atHome, MedicationOrderRow now) =>
        string.Equals(atHome.Dose.Trim(), now.Dose.Trim(), StringComparison.OrdinalIgnoreCase)
        && atHome.Route == now.Route
        && string.Equals(atHome.Frequency.Trim(), now.Frequency.Trim(), StringComparison.OrdinalIgnoreCase);

    private static string NameKey(string name) => name.Trim().ToLowerInvariant();

    private static string? Discrepancy(MedicationReconciliationClassification? decision, bool hasActiveOrder) => decision switch
    {
        MedicationReconciliationClassification.Continue when !hasActiveOrder =>
            "Recorded as continued at admission, but no active inpatient order exists.",
        MedicationReconciliationClassification.Stop when hasActiveOrder =>
            "Recorded as stopped at admission, but an active inpatient order exists.",
        MedicationReconciliationClassification.Hold when hasActiveOrder =>
            "Recorded as held at admission; check that the active order is the intended one.",
        _ => null,
    };
}

// ---- Shared -------------------------------------------------------------------------------------

/// <summary>
/// One medication order, read the same way by both queries in this file so the home list and the
/// delta can never disagree about what an order says.
/// </summary>
internal sealed record MedicationOrderRow(
    Guid Id,
    string MedicationName,
    Guid? MedicationDefinitionId,
    string Dose,
    MedicationRoute Route,
    string Frequency,
    MedicationSource Source,
    MedicationOrderStatus Status,
    DateOnly StartDate,
    DateOnly? EndDate,
    DateTimeOffset CreatedAt,
    string? Prescriber)
{
    internal static async Task<List<MedicationOrderRow>> ReadAsync(
        IApplicationDbContext dbContext, Guid patientId, int limit, CancellationToken cancellationToken) =>
        await dbContext.MedicationOrders.AsNoTracking()
            .Where(o => o.PatientId == patientId)
            .OrderByDescending(o => o.StartDate)
            .Take(limit)
            .Select(o => new MedicationOrderRow(
                o.Id, o.MedicationName, o.MedicationDefinitionId, o.Dose, o.Route, o.Frequency,
                o.Source, o.Status, o.StartDate, o.EndDate, o.CreatedAt,
                dbContext.AppUsers.Where(u => u.Id == o.PrescriberId)
                    .Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault()))
            .ToListAsync(cancellationToken);

    internal ProfileMedicationDto ToDto(DateTimeOffset now) => new(
        Id, MedicationName, Dose, Route.ToString(), Frequency, Source, Status, StartDate, EndDate,
        new ProvenanceDto(
            Source == MedicationSource.Home ? "Medication history (home list)" : "Prescriber order",
            Prescriber,
            CreatedAt,
            GetMedicationProfileCompletenessQueryHandler.AgeDays(now, CreatedAt)));
}

/// <summary>Which encounter "since admission" means: the one asked for, else the patient's latest.</summary>
internal static class ProfileEncounterReader
{
    internal sealed record EncounterRow(Guid Id, DateTimeOffset StartedAt);

    internal static async Task<EncounterRow?> ResolveAsync(
        IApplicationDbContext dbContext, Guid patientId, Guid? encounterId, CancellationToken cancellationToken)
    {
        // Ordered in memory: a DateTimeOffset ORDER BY does not translate on every provider.
        var candidates = await dbContext.Encounters.AsNoTracking()
            .Where(e => e.PatientId == patientId && (encounterId == null || e.Id == encounterId))
            .Select(e => new EncounterRow(e.Id, e.StartedAt))
            .Take(GetMedicationProfileCompletenessQuery.SectionLimit)
            .ToListAsync(cancellationToken);

        return candidates.OrderByDescending(e => e.StartedAt).FirstOrDefault();
    }
}
