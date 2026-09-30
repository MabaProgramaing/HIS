using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Features.Pharmacy.Doses;

// ---- The first dose of a new order (spec §12; HIS-120) -------------------------------------------
//
// HIS-094 reconciles doses the ward said something about. Its inbox is driven by
// MedicationAdministrationRecordedDomainEvent, which only fires from RecordGiven/RecordNotGiven --
// so a first dose that is verified, dispensed and then simply never given raises nothing at all, and
// reconciliation never learns of it. That silence is what this feature is for, and it is why the
// work is done by a sweep on a clock rather than by a handler waiting for an event.
//
// Pharmacy does not write the MAR. This reads it, and keeps its own row.

// ---- DTOs ----------------------------------------------------------------------------------------

public sealed record FirstDoseItemDto(
    Guid Id,
    Guid PharmacyOrderId,
    Guid PatientId,
    string PatientName,
    string? PatientMrn,
    string MedicationDisplay,
    OrderPriority Priority,
    FirstDoseStage Stage,
    bool IsPharmacySide,
    DateTimeOffset VerifiedAt,
    DateTimeOffset? DispensedAt,
    DateTimeOffset? DeliveredAt,
    DateTimeOffset? AdministeredAt,
    int ElapsedMinutes,
    int? SlaMinutes,
    bool IsSlaBreached,
    DateTimeOffset? BreachedAt,
    DateTimeOffset? EscalatedAt,
    DateTimeOffset? ResolvedAt,
    string? ClosureReason,
    Guid? WardId,
    string? WardName,
    string? BedLabel);

/// <summary>
/// One scheduled dose nobody has said anything about (spec §12; HIS-120). Deliberately separate
/// from HIS-094's <c>DosesToReconcileQuery</c>, which lists doses the ward <i>did</i> record an
/// outcome for: these two lists have different remedies, and merging them would hide the one that
/// needs chasing behind the one that needs accounting.
/// </summary>
public sealed record MissedDoseItemDto(
    Guid MedicationAdministrationId,
    Guid PatientId,
    string PatientName,
    string? PatientMrn,
    Guid MedicationOrderId,
    string MedicationName,
    string? Dose,
    DateTimeOffset ScheduledAt,
    int MinutesLate,
    Guid? PharmacyOrderId,
    bool HasUndeliveredDispense,
    Guid? WardId,
    string? WardName,
    string? BedLabel);

// ---- Reading -------------------------------------------------------------------------------------

/// <summary>The first-dose worklist: every new order whose first dose has not been given yet.</summary>
public sealed record FirstDoseWorklistQuery(
    Guid? WardId = null,
    bool BreachedOnly = false,
    bool IncludeResolved = false,
    int Limit = 200)
    : IQuery<Result<IReadOnlyList<FirstDoseItemDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:doses:read";
}

public sealed class FirstDoseWorklistQueryHandler(
    IApplicationDbContext dbContext, IDateTimeProvider clock, IOptions<PharmacyOptions> options)
    : IRequestHandler<FirstDoseWorklistQuery, Result<IReadOnlyList<FirstDoseItemDto>>>
{
    public async Task<Result<IReadOnlyList<FirstDoseItemDto>>> Handle(
        FirstDoseWorklistQuery request, CancellationToken cancellationToken)
    {
        var sla = options.Value.FirstDoseSla;
        var now = clock.UtcNow;

        var query = dbContext.FirstDoseTrackings.AsNoTracking().AsQueryable();

        if (!request.IncludeResolved)
            query = query.Where(t => t.ResolvedAt == null);

        if (request.BreachedOnly)
            query = query.Where(t => t.BreachedAt != null);

        // Materialised before ordering: SQLite cannot compare a DateTimeOffset.
        var rows = await query.ToListAsync(cancellationToken);

        if (rows.Count == 0)
            return Result.Success<IReadOnlyList<FirstDoseItemDto>>([]);

        var orderIds = rows.Select(r => r.PharmacyOrderId).Distinct().ToList();

        var orders = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => orderIds.Contains(o.Id))
            .Select(o => new { o.Id, o.MedicationDisplay })
            .ToDictionaryAsync(o => o.Id, o => o.MedicationDisplay, cancellationToken);

        var patients = await PatientLookup.ForAsync(
            dbContext, rows.Select(r => r.PatientId).Distinct().ToList(), cancellationToken);

        var items = rows
            .Select(row =>
            {
                var slaMinutes = sla.For(row.Priority);
                var place = patients.GetValueOrDefault(row.PatientId);

                return new FirstDoseItemDto(
                    row.Id,
                    row.PharmacyOrderId,
                    row.PatientId,
                    place?.Name ?? string.Empty,
                    place?.Mrn,
                    orders.GetValueOrDefault(row.PharmacyOrderId) ?? string.Empty,
                    row.Priority,
                    row.Stage,
                    FirstDoseRules.IsPharmacySide(row.Stage),
                    row.VerifiedAt,
                    row.DispensedAt,
                    row.DeliveredAt,
                    row.AdministeredAt,
                    row.ElapsedMinutes(now),
                    slaMinutes,
                    row.BreachedAt is not null || (row.IsOpen && FirstDoseRules.IsLate(row.VerifiedAt, now, slaMinutes)),
                    row.BreachedAt,
                    row.EscalatedAt,
                    row.ResolvedAt,
                    row.ClosureReason,
                    place?.WardId,
                    place?.WardName,
                    place?.BedLabel);
            })
            .Where(item => request.WardId is not { } ward || item.WardId == ward)
            // The most overdue leads, which is the same ordering the nursing round uses.
            .OrderByDescending(item => item.IsSlaBreached)
            .ThenByDescending(item => item.ElapsedMinutes)
            .Take(request.Limit)
            .ToList();

        return Result.Success<IReadOnlyList<FirstDoseItemDto>>(items);
    }
}

/// <summary>
/// Scheduled doses that have gone silent (spec §12; HIS-120): past their time by more than the
/// round window, with no outcome recorded at all.
/// </summary>
public sealed record MissedDoseWorklistQuery(Guid? WardId = null, int? WindowMinutes = null, int Limit = 200)
    : IQuery<Result<IReadOnlyList<MissedDoseItemDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:doses:read";
}

public sealed class MissedDoseWorklistQueryHandler(
    IApplicationDbContext dbContext, IDateTimeProvider clock, IOptions<PharmacyOptions> options)
    : IRequestHandler<MissedDoseWorklistQuery, Result<IReadOnlyList<MissedDoseItemDto>>>
{
    public async Task<Result<IReadOnlyList<MissedDoseItemDto>>> Handle(
        MissedDoseWorklistQuery request, CancellationToken cancellationToken)
    {
        var window = request.WindowMinutes ?? options.Value.FirstDoseSla.SilentGapWindowMinutes;
        var now = clock.UtcNow;

        // Only Scheduled rows: a dose the ward recorded an outcome for is HIS-094's list, not this
        // one. Materialised before the window comparison -- SQLite cannot compare a DateTimeOffset.
        var scheduled = await dbContext.MedicationAdministrations.AsNoTracking()
            .Where(a => a.Status == MedicationAdministrationStatus.Scheduled)
            .Select(a => new
            {
                a.Id,
                a.PatientId,
                a.MedicationOrderId,
                a.MedicationName,
                a.Dose,
                a.ScheduledAt,
            })
            .ToListAsync(cancellationToken);

        var gaps = scheduled
            .Where(a => FirstDoseRules.IsSilentGap(MedicationAdministrationStatus.Scheduled, a.ScheduledAt, now, window))
            .ToList();

        if (gaps.Count == 0)
            return Result.Success<IReadOnlyList<MissedDoseItemDto>>([]);

        var medicationOrderIds = gaps.Select(a => a.MedicationOrderId).Distinct().ToList();

        // The current pharmacy order for each medication order, and whether anything dispensed for
        // it is still sitting undelivered -- which is the difference between "the ward has it and
        // has not given it" and "it never arrived".
        var pharmacyOrders = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => medicationOrderIds.Contains(o.MedicationOrderId) && o.IsCurrentVersion)
            .Select(o => new { o.Id, o.MedicationOrderId })
            .ToListAsync(cancellationToken);

        var orderByMedicationOrder = pharmacyOrders
            .GroupBy(o => o.MedicationOrderId)
            .ToDictionary(g => g.Key, g => g.First().Id);

        var pharmacyOrderIds = orderByMedicationOrder.Values.ToList();

        var undelivered = await dbContext.Dispenses.AsNoTracking()
            .Where(d => pharmacyOrderIds.Contains(d.PharmacyOrderId) && d.DeliveredAt == null)
            .Select(d => d.PharmacyOrderId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var patients = await PatientLookup.ForAsync(
            dbContext, gaps.Select(a => a.PatientId).Distinct().ToList(), cancellationToken);

        var items = gaps
            .Select(a =>
            {
                var pharmacyOrderId = orderByMedicationOrder.TryGetValue(a.MedicationOrderId, out var id) ? id : (Guid?)null;
                var place = patients.GetValueOrDefault(a.PatientId);

                return new MissedDoseItemDto(
                    a.Id,
                    a.PatientId,
                    place?.Name ?? string.Empty,
                    place?.Mrn,
                    a.MedicationOrderId,
                    a.MedicationName,
                    a.Dose,
                    a.ScheduledAt,
                    (int)(now - a.ScheduledAt).TotalMinutes,
                    pharmacyOrderId,
                    pharmacyOrderId is { } order && undelivered.Contains(order),
                    place?.WardId,
                    place?.WardName,
                    place?.BedLabel);
            })
            .Where(item => request.WardId is not { } ward || item.WardId == ward)
            .OrderByDescending(item => item.MinutesLate)
            .Take(request.Limit)
            .ToList();

        return Result.Success<IReadOnlyList<MissedDoseItemDto>>(items);
    }
}

/// <summary>Where the patient is, for a worklist row. Read from the active admission, as HIS-094 does.</summary>
internal sealed record PatientPlace(string Name, string? Mrn, Guid? WardId, string? WardName, string? BedLabel);

internal static class PatientLookup
{
    internal static async Task<Dictionary<Guid, PatientPlace>> ForAsync(
        IApplicationDbContext dbContext, List<Guid> patientIds, CancellationToken cancellationToken)
    {
        if (patientIds.Count == 0)
            return [];

        var patients = await dbContext.Patients.AsNoTracking()
            .Where(p => patientIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Name.FirstName, p.Name.LastName, p.Mrn })
            .ToListAsync(cancellationToken);

        var admissions = await dbContext.Admissions.AsNoTracking()
            .Where(a => patientIds.Contains(a.PatientId) && a.Status == AdmissionStatus.Active)
            .Select(a => new { a.PatientId, a.WardId, a.BedId })
            .ToListAsync(cancellationToken);

        var wardIds = admissions.Select(a => a.WardId).Distinct().ToList();

        var wards = await dbContext.Wards.AsNoTracking()
            .Where(w => wardIds.Contains(w.Id))
            .ToDictionaryAsync(w => w.Id, w => w.NameEn, cancellationToken);

        var bedIds = admissions.Select(a => a.BedId).OfType<Guid>().Distinct().ToList();

        var beds = await dbContext.Beds.AsNoTracking()
            .Where(b => bedIds.Contains(b.Id))
            .ToDictionaryAsync(b => b.Id, b => b.Code, cancellationToken);

        return patients.ToDictionary(
            p => p.Id,
            p =>
            {
                var admission = admissions.Find(a => a.PatientId == p.Id);

                return new PatientPlace(
                    $"{p.FirstName} {p.LastName}".Trim(),
                    p.Mrn,
                    admission?.WardId,
                    admission is null ? null : wards.GetValueOrDefault(admission.WardId),
                    admission?.BedId is { } bed ? beds.GetValueOrDefault(bed) : null);
            });
    }
}

// ---- The sweep -----------------------------------------------------------------------------------

/// <summary>
/// Advances every open first-dose record and escalates the ones that are late (spec §12; HIS-120).
///
/// <para>
/// A MediatR command rather than logic inside the hosted service, for the same reason
/// <c>ExpireStaleReservationsCommand</c> is: it is then idempotent, callable on demand, and testable
/// without starting a host. Running it twice in the same minute changes nothing the second time.
/// </para>
///
/// <para>
/// <b>It is <see cref="ISystemDispatchedRequest"/>, and the alternative would have been a silent off
/// switch (HIS-174).</b> The sweep is sent from <c>FirstDoseSweepHostedService</c> inside a
/// <c>BackgroundService</c> scope, where there is no <c>HttpContext</c>: <c>CurrentUserService</c>
/// reports unauthenticated, and <c>AuthorizationBehavior</c> returns <c>Auth.Unauthenticated</c>
/// <em>before</em> any permission is examined. So giving this command an <see cref="IRequirePermission"/>
/// would make it fail on every tick, turn the coverage guard green, and stop a clinical safety sweep
/// with nothing reporting it.
/// </para>
///
/// <para>
/// <b>"Callable on demand" above means callable by a test or another server-side caller, not by a
/// request.</b> Nothing routes this command today — the only non-test sender is the hosted service —
/// and if a pharmacist should ever be able to force a sweep, the pattern is a second, permission-gated
/// command that delegates to this one, as <c>RequestReservationExpirySweepCommand</c> does for
/// <c>ExpireStaleReservationsCommand</c>. <b>Adding an endpoint is not the same decision as declaring
/// this marker, and this marker does not authorise one.</b>
/// </para>
/// </summary>
public sealed record SweepFirstDosesCommand : ICommand<Result<FirstDoseSweepDto>>, ISystemDispatchedRequest;

public sealed record FirstDoseSweepDto(int Evaluated, int Administered, int ClosedWithoutDose, int NewlyBreached, int Escalated);

public sealed class SweepFirstDosesCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider clock, IOptions<PharmacyOptions> options)
    : IRequestHandler<SweepFirstDosesCommand, Result<FirstDoseSweepDto>>
{
    public async Task<Result<FirstDoseSweepDto>> Handle(SweepFirstDosesCommand request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var sla = options.Value.FirstDoseSla;

        var open = await dbContext.FirstDoseTrackings
            .Where(t => t.ResolvedAt == null)
            .ToListAsync(cancellationToken);

        if (open.Count == 0)
            return Result.Success(new FirstDoseSweepDto(0, 0, 0, 0, 0));

        var orderIds = open.Select(t => t.PharmacyOrderId).Distinct().ToList();

        var orders = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => orderIds.Contains(o.Id))
            .Select(o => new { o.Id, o.Status, o.PharmacyLocationId, o.MedicationOrderId })
            .ToListAsync(cancellationToken);

        var orderById = orders.ToDictionary(o => o.Id);

        // FinalizedAt, not "dispensed at": a dispense is only really dispensed once it is final,
        // and an abandoned draft must not stop the clock.
        var dispenses = await dbContext.Dispenses.AsNoTracking()
            .Where(d => orderIds.Contains(d.PharmacyOrderId))
            .Select(d => new { d.PharmacyOrderId, d.FinalizedAt, d.DeliveredAt })
            .ToListAsync(cancellationToken);

        var medicationOrderIds = open.Select(t => t.MedicationOrderId).OfType<Guid>().Distinct().ToList();

        var administrations = await dbContext.MedicationAdministrations.AsNoTracking()
            .Where(a => medicationOrderIds.Contains(a.MedicationOrderId))
            .Select(a => new { a.Id, a.MedicationOrderId, a.Status, a.ScheduledAt, a.AdministeredAt })
            .ToListAsync(cancellationToken);

        var administered = 0;
        var closed = 0;
        var breached = 0;
        var escalated = 0;

        foreach (var tracking in open)
        {
            var forOrder = dispenses.Where(d => d.PharmacyOrderId == tracking.PharmacyOrderId).ToList();

            // The earliest of each, because this row is about the FIRST dose: a later dispense for a
            // continuing order says nothing about how long the first one took.
            var dispensedAt = forOrder.Select(d => d.FinalizedAt).OfType<DateTimeOffset>().Order().ToList();
            var deliveredAt = forOrder.Select(d => d.DeliveredAt).OfType<DateTimeOffset>().Order().ToList();

            var given = tracking.MedicationOrderId is { } medicationOrderId
                ? administrations
                    .Where(a => a.MedicationOrderId == medicationOrderId && a.Status == MedicationAdministrationStatus.Given)
                    .OrderBy(a => a.ScheduledAt)
                    .FirstOrDefault()
                : null;

            tracking.Advance(
                now,
                dispensedAt.Count == 0 ? null : dispensedAt[0],
                deliveredAt.Count == 0 ? null : deliveredAt[0],
                given is null ? null : given.AdministeredAt ?? given.ScheduledAt,
                given?.Id);

            if (tracking.Stage is FirstDoseStage.Administered)
            {
                administered++;
                continue;
            }

            // A discontinued or cancelled order is not a first dose anybody is waiting for, and a
            // coded not-given outcome is a decision somebody recorded rather than a gap. Both close
            // the row without a breach -- counting them as late would make the list untrustworthy.
            if (orderById.TryGetValue(tracking.PharmacyOrderId, out var order)
                && order.Status is PharmacyOrderStatus.Discontinued or PharmacyOrderStatus.Cancelled or PharmacyOrderStatus.Rejected)
            {
                tracking.CloseWithoutAdministration(now, $"The order was {order.Status}.");
                closed++;
                continue;
            }

            var notGiven = tracking.MedicationOrderId is { } orderId
                ? administrations.Find(a => a.MedicationOrderId == orderId && DoseReconciliation.WasNotGiven(a.Status))
                : null;

            if (notGiven is not null)
            {
                // HIS-094 owns what happens next to the medicine itself; this row's question -- "is
                // anybody waiting for a first dose" -- has been answered.
                tracking.CloseWithoutAdministration(now, $"The ward recorded {notGiven.Status}; dose reconciliation has it.");
                closed++;
                continue;
            }

            if (!FirstDoseRules.IsLate(tracking.VerifiedAt, now, sla.For(tracking.Priority)))
                continue;

            if (tracking.Breach(now))
                breached++;

            // Escalating raises the event, and the once-only guard lives on the row rather than in
            // this loop -- so a second sweep, or a second process, cannot raise it again.
            if (tracking.Escalate(now, order?.PharmacyLocationId))
                escalated++;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new FirstDoseSweepDto(open.Count, administered, closed, breached, escalated));
    }
}

// ---- Starting the clock ---------------------------------------------------------------------------

/// <summary>
/// Opens the first-dose record when an order is verified (spec §12; HIS-120).
///
/// <para>
/// Only for a genuinely new order, and only for an admitted patient: a continuing order's "first
/// dose" already happened, and an outpatient's dose is not something a ward is waiting for. Both
/// checks are here rather than in the caller so the rule has one home.
/// </para>
/// </summary>
public static class FirstDoseClock
{
    public static async Task StartAsync(
        IApplicationDbContext dbContext,
        PharmacyOrder order,
        DateTimeOffset verifiedAt,
        CancellationToken cancellationToken)
    {
        // A re-verified or amended order runs this again; one row per order, so the second call is a
        // no-op rather than a second clock started from a later time.
        if (await dbContext.FirstDoseTrackings.AsNoTracking()
                .AnyAsync(t => t.PharmacyOrderId == order.Id, cancellationToken))
        {
            return;
        }

        // An earlier version of the same medication order already had its first dose tracked. The
        // question "has this patient had the first dose" is about the medicine, not the paperwork.
        var supersedes = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => o.MedicationOrderId == order.MedicationOrderId && o.Id != order.Id)
            .Select(o => o.Id)
            .ToListAsync(cancellationToken);

        if (supersedes.Count > 0
            && await dbContext.FirstDoseTrackings.AsNoTracking()
                .AnyAsync(t => supersedes.Contains(t.PharmacyOrderId), cancellationToken))
        {
            return;
        }

        // Inpatient only. §12 is about a ward waiting for a medicine that has not arrived; an
        // outpatient collects at the counter, which HIS-084 already tracks with its own clock.
        var isAdmitted = await dbContext.Admissions.AsNoTracking()
            .AnyAsync(a => a.PatientId == order.PatientId && a.Status == AdmissionStatus.Active, cancellationToken);

        if (!isAdmitted)
            return;

        // Added to its own set outright: a child handed to a tracked parent is inferred Modified,
        // and the insert becomes an UPDATE of a row that was never written (HIS-104).
        dbContext.FirstDoseTrackings.Add(FirstDoseTracking.Open(
            order.Id, order.PatientId, order.Priority, verifiedAt, order.MedicationOrderId));
    }
}
