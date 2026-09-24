using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Pharmacy.Governance;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Features.Pharmacy.PatientProfile;

// ---- DTOs ------------------------------------------------------------------------------------

/// <summary>The kinds of event on the profile timeline; the client filters by these.</summary>
public static class ProfileEventKinds
{
    public const string Order = "order";
    public const string Verification = "verification";
    public const string Clarification = "clarification";
    public const string Dispense = "dispense";
    public const string Delivery = "delivery";
    public const string Reversal = "reversal";
    public const string Return = "return";
    public const string Intervention = "intervention";

    public static readonly IReadOnlyList<string> All =
        [Order, Verification, Clarification, Dispense, Delivery, Reversal, Return, Intervention];
}

/// <summary>One thing that happened to the patient's medication, whatever table it lives in.</summary>
public sealed record ProfileEventDto(
    string Kind,
    Guid Id,
    DateTimeOffset OccurredAt,
    string Title,
    string? Detail,
    string? Status,
    Guid? PharmacyOrderId,
    // Where to open it: the order review for anything on an order, the interventions page otherwise.
    string Route);

/// <summary>What is pinned at the top: the things a pharmacist must not miss before touching anything.</summary>
public sealed record ProfileFlagsDto(
    IReadOnlyList<string> ActiveAllergies,
    IReadOnlyList<ProfileAlertDto> ActiveAlerts,
    IReadOnlyList<string> HighAlertMedications,
    IReadOnlyList<string> ControlledMedications,
    IReadOnlyList<string> RestrictedAntimicrobials,
    bool DecisionSupportUnavailable);

public sealed record ProfileAlertDto(Guid Id, string AlertType, string Severity, string Message, string? Recommendation, DateTimeOffset RaisedAt);

/// <summary>An order still moving through the pipeline: the "open in queue" list.</summary>
public sealed record ProfilePendingOrderDto(
    Guid Id,
    string MedicationDisplay,
    PharmacyOrderStatus Status,
    OrderPriority Priority,
    DateTimeOffset ReceivedAt,
    bool IsVerifiedForCurrentVersion,
    int OpenClarificationCount);

public sealed record PatientMedicationProfileDto(
    Guid PatientId,
    string PatientName,
    string? PatientMrn,
    DateOnly DateOfBirth,
    ProfileFlagsDto Flags,
    PatientParametersDto Parameters,
    IReadOnlyList<ProfilePendingOrderDto> PendingOrders,
    PagedResult<ProfileEventDto> Timeline,
    IReadOnlyList<string> Kinds,
    DateTimeOffset GeneratedAt);

// ---- Query -----------------------------------------------------------------------------------

/// <summary>
/// The patient medication profile (HIS-065): one page per patient. The timeline is a union of the
/// read models pharmacy already keeps -- orders, verifications, clarifications, dispenses,
/// deliveries, reversals, returns, interventions -- each read bounded and folded in memory, then
/// filtered by kind and date and paged; the flags are the EMR allergy record and the CDS alerts
/// (read, never re-derived, spec §17/§19) plus what the open orders themselves say; the parameters
/// card is the HIS-055 reader with the renal/hepatic needs of every open order applied. No new tables.
/// </summary>
public sealed record GetPatientMedicationProfileQuery(
    Guid PatientId,
    IReadOnlyList<string>? Kinds = null,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    int PageNumber = 1,
    int PageSize = 50) : IQuery<Result<PatientMedicationProfileDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:orders:read";

    /// <summary>How many rows of each kind are read before the union; older history is out of the profile's window.</summary>
    public const int PerKindLimit = 200;
}

public sealed class GetPatientMedicationProfileQueryValidator : AbstractValidator<GetPatientMedicationProfileQuery>
{
    public GetPatientMedicationProfileQueryValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
        RuleForEach(x => x.Kinds).Must(k => ProfileEventKinds.All.Contains(k))
            .WithMessage(k => $"'{k}' is not a timeline kind.");
        RuleFor(x => x).Must(x => x.FromDate is null || x.ToDate is null || x.FromDate <= x.ToDate)
            .WithMessage("The date window is inverted.");
    }
}

public sealed class GetPatientMedicationProfileQueryHandler(
    IApplicationDbContext dbContext, IDateTimeProvider clock, IOptions<PharmacyOptions> options,
    ICurrentUserService currentUser)
    : IRequestHandler<GetPatientMedicationProfileQuery, Result<PatientMedicationProfileDto>>
{
    public async Task<Result<PatientMedicationProfileDto>> Handle(GetPatientMedicationProfileQuery request, CancellationToken cancellationToken)
    {
        var patient = await dbContext.Patients.AsNoTracking()
            .Where(p => p.Id == request.PatientId)
            .Select(p => new { p.Id, p.Mrn, p.Name.FirstName, p.Name.LastName, p.DateOfBirth })
            .FirstOrDefaultAsync(cancellationToken);

        if (patient is null)
            return Result.Failure<PatientMedicationProfileDto>(Error.NotFound("Patient.NotFound", "The patient does not exist."));

        // A patient with no pharmacy order is somebody this pharmacist has no working relationship
        // with. Reading their profile is allowed, and recorded and reviewed (spec §47; HIS-099).
        if (currentUser.UserId is { } readerId
            && await BreakGlassGate.CheckAsync(dbContext, readerId, request.PatientId, clock.UtcNow, cancellationToken)
                is { } breakGlass)
        {
            return Result.Failure<PatientMedicationProfileDto>(breakGlass);
        }

        var now = clock.UtcNow;
        const int limit = GetPatientMedicationProfileQuery.PerKindLimit;

        // Orders, with the concept flags the header and the parameters card need.
        var orders = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => o.PatientId == request.PatientId)
            .OrderByDescending(o => o.Id)
            .Take(limit)
            .Select(o => new
            {
                o.Id,
                o.MedicationDisplay,
                o.DoseDisplay,
                o.FrequencyDisplay,
                o.Status,
                o.Priority,
                o.ReceivedAt,
                o.OrderVersion,
                Concept = dbContext.MedicationConcepts.Where(c => c.Id == o.MedicationConceptId)
                    .Select(c => new { c.IsHighAlert, c.IsControlled, c.AntimicrobialLevel, c.RequiresRenalAdjustment, c.RequiresHepaticAdjustment })
                    .FirstOrDefault(),
                IsVerified = dbContext.PharmacyVerifications.Any(
                    v => v.PharmacyOrderId == o.Id && v.OrderVersion == o.OrderVersion
                         && (v.Outcome == VerificationOutcome.Verified || v.Outcome == VerificationOutcome.VerifiedWithIntervention)),
                OpenClarifications = dbContext.PrescriberClarifications.Count(c => c.PharmacyOrderId == o.Id && c.Status == ClarificationStatus.Open),
            })
            .ToListAsync(cancellationToken);
        var orderIds = orders.Select(o => o.Id).ToList();
        var medicationByOrder = orders.ToDictionary(o => o.Id, o => o.MedicationDisplay);

        var open = orders.Where(o => o.Status is not (PharmacyOrderStatus.Dispensed or PharmacyOrderStatus.Cancelled or PharmacyOrderStatus.Rejected)).ToList();

        // ---- Flags ----------------------------------------------------------------------------
        var allergies = await dbContext.Allergies.AsNoTracking()
            .Where(a => a.PatientId == request.PatientId && a.Status == AllergyStatus.Active)
            .OrderByDescending(a => a.Criticality).ThenBy(a => a.Id)
            .Select(a => a.Allergen + " (" + a.Severity.ToString() + ")")
            .Take(25)
            .ToListAsync(cancellationToken);

        var alerts = await dbContext.ClinicalAlerts.AsNoTracking()
            .Where(a => a.PatientId == request.PatientId && a.Status == ClinicalAlertStatus.Active)
            .OrderByDescending(a => a.Severity).ThenBy(a => a.Id)
            .Take(25)
            .Select(a => new ProfileAlertDto(a.Id, a.AlertType.ToString(), a.Severity.ToString(), a.Message, a.Recommendation, a.CreatedAt))
            .ToListAsync(cancellationToken);

        var decisionSupportUnavailable =
            !await dbContext.DrugInteractionRules.AsNoTracking().AnyAsync(r => r.IsActive, cancellationToken)
            && !await dbContext.AllergyCrossReactivityRules.AsNoTracking().AnyAsync(r => r.IsActive, cancellationToken)
            && !await dbContext.MedicationDoseRules.AsNoTracking().AnyAsync(r => r.IsActive, cancellationToken);

        var flags = new ProfileFlagsDto(
            allergies,
            alerts,
            open.Where(o => o.Concept?.IsHighAlert == true).Select(o => o.MedicationDisplay).Distinct().ToList(),
            open.Where(o => o.Concept?.IsControlled == true).Select(o => o.MedicationDisplay).Distinct().ToList(),
            open.Where(o => o.Concept?.AntimicrobialLevel is AntimicrobialRestrictionLevel.Restricted or AntimicrobialRestrictionLevel.ApprovalRequired)
                .Select(o => o.MedicationDisplay).Distinct().ToList(),
            decisionSupportUnavailable);

        // ---- Parameters (HIS-055) --------------------------------------------------------------
        var parameters = await PatientParametersReader.ReadAsync(
            dbContext, request.PatientId,
            open.Any(o => o.Concept?.RequiresRenalAdjustment == true),
            open.Any(o => o.Concept?.RequiresHepaticAdjustment == true),
            now, options.Value.ParameterMaxAge, cancellationToken);

        // ---- Timeline -------------------------------------------------------------------------
        var events = new List<ProfileEventDto>();

        events.AddRange(orders.Select(o => new ProfileEventDto(
            ProfileEventKinds.Order, o.Id, o.ReceivedAt, o.MedicationDisplay,
            Join(o.DoseDisplay, o.FrequencyDisplay, $"{o.Priority}"), o.Status.ToString(), o.Id, QueueRoute(o.Id))));

        if (orderIds.Count > 0)
        {
            var verifications = await dbContext.PharmacyVerifications.AsNoTracking()
                .Where(v => orderIds.Contains(v.PharmacyOrderId))
                .OrderByDescending(v => v.Id).Take(limit)
                .Select(v => new { v.Id, v.PharmacyOrderId, v.VerifiedAt, v.Outcome, v.Notes, v.OrderVersion })
                .ToListAsync(cancellationToken);
            events.AddRange(verifications.Select(v => new ProfileEventDto(
                ProfileEventKinds.Verification, v.Id, v.VerifiedAt, medicationByOrder.GetValueOrDefault(v.PharmacyOrderId, string.Empty),
                Join($"v{v.OrderVersion}", v.Notes), v.Outcome.ToString(), v.PharmacyOrderId, QueueRoute(v.PharmacyOrderId))));

            var clarifications = await dbContext.PrescriberClarifications.AsNoTracking()
                .Where(c => orderIds.Contains(c.PharmacyOrderId))
                .OrderByDescending(c => c.Id).Take(limit)
                .Select(c => new { c.Id, c.PharmacyOrderId, c.RaisedAt, c.IssueType, c.Question, c.Status })
                .ToListAsync(cancellationToken);
            events.AddRange(clarifications.Select(c => new ProfileEventDto(
                ProfileEventKinds.Clarification, c.Id, c.RaisedAt, medicationByOrder.GetValueOrDefault(c.PharmacyOrderId, string.Empty),
                Join(c.IssueType.ToString(), c.Question), c.Status.ToString(), c.PharmacyOrderId, QueueRoute(c.PharmacyOrderId))));
        }

        var dispenses = await dbContext.Dispenses.AsNoTracking()
            .Where(d => d.PatientId == request.PatientId)
            .OrderByDescending(d => d.Id).Take(limit)
            .Select(d => new
            {
                d.Id, d.Number, d.PharmacyOrderId, d.Status, d.FinalizedAt, d.CreatedAt, d.DeliveredAt, d.ReversedAt, d.ReversalReason, d.ReversalOfDispenseId,
                LineCount = d.Lines.Count,
                Location = dbContext.PharmacyLocations.Where(l => l.Id == d.PharmacyLocationId).Select(l => l.NameEn).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);
        foreach (var d in dispenses)
        {
            var medication = medicationByOrder.GetValueOrDefault(d.PharmacyOrderId, string.Empty);
            var kind = d.ReversalOfDispenseId is null ? ProfileEventKinds.Dispense : ProfileEventKinds.Reversal;
            events.Add(new ProfileEventDto(
                kind, d.Id, d.FinalizedAt ?? d.CreatedAt, medication,
                Join(d.Number, d.Location, $"{d.LineCount} line(s)"), d.Status.ToString(), d.PharmacyOrderId, QueueRoute(d.PharmacyOrderId)));

            if (d.DeliveredAt is { } deliveredAt)
            {
                events.Add(new ProfileEventDto(
                    ProfileEventKinds.Delivery, d.Id, deliveredAt, medication, Join(d.Number, d.Location), "Delivered", d.PharmacyOrderId, QueueRoute(d.PharmacyOrderId)));
            }

            if (d.ReversedAt is { } reversedAt && d.ReversalOfDispenseId is null)
            {
                events.Add(new ProfileEventDto(
                    ProfileEventKinds.Reversal, d.Id, reversedAt, medication, Join(d.Number, d.ReversalReason), "Reversed", d.PharmacyOrderId, QueueRoute(d.PharmacyOrderId)));
            }
        }

        var returns = await dbContext.PharmacyReturns.AsNoTracking()
            .Where(r => r.PatientId == request.PatientId)
            .OrderByDescending(r => r.Id).Take(limit)
            .Select(r => new { r.Id, r.Number, r.PharmacyOrderId, r.ReturnedAt, r.Status, r.Notes })
            .ToListAsync(cancellationToken);
        events.AddRange(returns.Select(r => new ProfileEventDto(
            ProfileEventKinds.Return, r.Id, r.ReturnedAt, medicationByOrder.GetValueOrDefault(r.PharmacyOrderId, string.Empty),
            Join(r.Number, r.Notes), r.Status.ToString(), r.PharmacyOrderId, QueueRoute(r.PharmacyOrderId))));

        var interventions = await dbContext.ClinicalPharmacyInterventions.AsNoTracking()
            .Where(i => i.PatientId == request.PatientId)
            .OrderByDescending(i => i.Id).Take(limit)
            .Select(i => new { i.Id, i.PharmacyOrderId, i.RaisedAt, i.InterventionType, i.Severity, i.Recommendation, i.Outcome })
            .ToListAsync(cancellationToken);
        events.AddRange(interventions.Select(i => new ProfileEventDto(
            ProfileEventKinds.Intervention, i.Id, i.RaisedAt,
            i.PharmacyOrderId is { } oid ? medicationByOrder.GetValueOrDefault(oid, string.Empty) : i.InterventionType.ToString(),
            Join(i.InterventionType.ToString(), i.Severity.ToString(), i.Recommendation), i.Outcome.ToString(), i.PharmacyOrderId,
            i.PharmacyOrderId is { } route ? QueueRoute(route) : "/pharmacy/interventions")));

        // Filter and page in memory: the reads above are bounded, and a DateTimeOffset comparison
        // does not translate on every provider.
        IEnumerable<ProfileEventDto> filtered = events;
        if (request.Kinds is { Count: > 0 })
            filtered = filtered.Where(e => request.Kinds.Contains(e.Kind));
        if (request.FromDate is { } from)
        {
            var fromAt = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            filtered = filtered.Where(e => e.OccurredAt >= fromAt);
        }
        if (request.ToDate is { } to)
        {
            var toAt = new DateTimeOffset(to.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);
            filtered = filtered.Where(e => e.OccurredAt <= toAt);
        }

        var ordered = filtered.OrderByDescending(e => e.OccurredAt).ThenBy(e => e.Kind).ThenBy(e => e.Id).ToList();
        var page = ordered.Skip((request.PageNumber - 1) * request.PageSize).Take(request.PageSize).ToList();

        var pending = open
            .OrderBy(o => o.Priority == OrderPriority.Stat ? 0 : o.Priority == OrderPriority.Urgent ? 1 : 2)
            .ThenBy(o => o.ReceivedAt).ThenBy(o => o.Id)
            .Select(o => new ProfilePendingOrderDto(o.Id, o.MedicationDisplay, o.Status, o.Priority, o.ReceivedAt, o.IsVerified, o.OpenClarifications))
            .ToList();

        return Result.Success(new PatientMedicationProfileDto(
            patient.Id,
            $"{patient.FirstName} {patient.LastName}",
            patient.Mrn,
            patient.DateOfBirth,
            flags,
            parameters,
            pending,
            new PagedResult<ProfileEventDto>(page, ordered.Count, request.PageNumber, request.PageSize),
            ProfileEventKinds.All,
            now));
    }

    private static string QueueRoute(Guid orderId) => $"/pharmacy/queue/{orderId}";

    private static string? Join(params string?[] parts)
    {
        var text = string.Join(" · ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));
        return text.Length == 0 ? null : text;
    }
}
