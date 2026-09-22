using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Analytics;

// ---- Turnaround at the tail, and the outpatient journey (spec §46.4; HIS-122) ---------------------
//
// HIS-100's GetTurnaroundReportQuery already measures the pharmacy order's clock -- received, first
// verified, first dispensed -- with a mean and a median, and its own doc already argues for the
// median. That query is left alone. Two things were missing.
//
// The first is the TAIL. A median says what a typical order did; it says nothing about the order
// that took four hours, and a turnaround target is broken by the tail rather than by the middle.
// p90 and p99 sit beside the mean and the median rather than replacing them: three numbers that
// answer three different questions.
//
// The second is the OUTPATIENT JOURNEY. The existing report measures a PharmacyOrder, which is the
// pharmacy's internal clock and is the same shape for an inpatient. An outpatient prescription is a
// different journey and a longer one -- written, filled, then collected at a counter -- and the part
// a patient actually experiences is the end of it, which no existing figure measures at all.

/// <summary>
/// Percentiles over a set of measured durations (spec §46.4; HIS-122).
///
/// <para>
/// <b>Nearest-rank on the sorted values</b>, which is the definition that always returns a figure
/// somebody actually waited. Interpolating between two orders produces a number no order ever
/// experienced, and a manager reading "p90 = 47.5 minutes" is entitled to assume some order took
/// about 47.5 minutes.
/// </para>
/// </summary>
public static class PercentileMath
{
    /// <summary>
    /// The value at or below which <paramref name="percentile"/> per cent of the sample falls. Null
    /// for an empty sample — <b>never zero</b>, because "nothing happened" and "everything was
    /// instant" are opposite facts and a chart cannot tell them apart once both are 0.
    /// </summary>
    public static decimal? At(IReadOnlyList<decimal> values, int percentile)
    {
        if (values.Count == 0)
            return null;

        if (percentile is < 1 or > 100)
            throw new ArgumentOutOfRangeException(nameof(percentile), "A percentile is between 1 and 100.");

        var sorted = values.OrderBy(v => v).ToList();

        // Nearest-rank: ceil(p/100 * n), clamped into the list. With n = 10 and p = 90 that is the
        // 9th value, and with p = 99 it is the 10th -- the slowest one, which is the point of p99 on
        // a small sample rather than a defect in it.
        var rank = (int)Math.Ceiling(percentile / 100m * sorted.Count);

        return decimal.Round(sorted[Math.Clamp(rank, 1, sorted.Count) - 1], 1);
    }

    /// <summary>The mean. Kept beside the percentiles because it is the one figure that moves when any value moves.</summary>
    public static decimal? Mean(IReadOnlyList<decimal> values) =>
        values.Count == 0 ? null : decimal.Round(values.Average(), 1);
}

// ---- DTOs -----------------------------------------------------------------------------------------

/// <summary>
/// One measured step, with the volume behind it (spec §46.4; HIS-122). The count is not decoration:
/// a p99 over four orders is a different claim from a p99 over four thousand, and a manager cannot
/// read the percentile safely without it.
/// </summary>
public sealed record TurnaroundStepDto(
    string Step,
    int Count,
    decimal? MeanMinutes,
    decimal? P50Minutes,
    decimal? P90Minutes,
    decimal? P99Minutes,
    int WithinTargetCount,
    int TargetMinutes);

public sealed record TurnaroundPercentileReportDto(
    DateOnly FromDate,
    DateOnly ToDate,
    int OrdersReceived,
    IReadOnlyList<TurnaroundStepDto> Steps);

/// <summary>
/// The outpatient prescription's journey (spec §46.4; HIS-122): received, filled, collected.
///
/// <para>
/// Deliberately a different report from the pharmacy order's turnaround, not an extra column on it.
/// The last step — the wait at the counter — is the part a patient experiences and the part no
/// order-level figure sees at all.
/// </para>
///
/// <para>
/// <b>The clock starts when the pharmacy received the prescription, not when it was written.</b>
/// <see cref="OutpatientPrescription"/> records <c>ValidFrom</c> as a <b>date</b> and has no
/// prescribed-at instant, so a minutes-level "written to filled" is not measurable from what is
/// kept; the order's <c>ReceivedAt</c> is a real business instant and is the earliest honest
/// anchor. Using the row's audit <c>CreatedAt</c> instead would look like an answer and be an
/// artefact of when a record happened to be saved.
/// </para>
/// </summary>
public sealed record OutpatientTurnaroundReportDto(
    DateOnly FromDate,
    DateOnly ToDate,
    int PrescriptionsReceived,
    int PrescriptionsFilled,
    int PrescriptionsCollected,
    IReadOnlyList<TurnaroundStepDto> Steps);

// ---- Turnaround percentiles -------------------------------------------------------------------------

public sealed record GetTurnaroundPercentilesQuery(
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    Guid? PharmacyLocationId = null,
    Guid? PharmacistUserId = null,
    int TargetMinutes = 60) : IQuery<Result<TurnaroundPercentileReportDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:analytics:read";
}

public sealed class GetTurnaroundPercentilesQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetTurnaroundPercentilesQuery, Result<TurnaroundPercentileReportDto>>
{
    public async Task<Result<TurnaroundPercentileReportDto>> Handle(
        GetTurnaroundPercentilesQuery request, CancellationToken cancellationToken)
    {
        var to = request.ToDate ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var from = request.FromDate ?? to.AddDays(-30);

        if (to < from)
        {
            return Result.Failure<TurnaroundPercentileReportDto>(Error.Validation(
                "Turnaround.BadPeriod", "The end of the period cannot precede its start."));
        }

        var window = new DateWindow(from, to);
        var target = Math.Clamp(request.TargetMinutes, 1, 1440);

        // Materialised before the window test: SQLite cannot compare a DateTimeOffset.
        var orders = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => request.PharmacyLocationId == null || o.PharmacyLocationId == request.PharmacyLocationId)
            .Select(o => new { o.Id, o.ReceivedAt })
            .ToListAsync(cancellationToken);

        var received = orders.Where(o => window.Contains(o.ReceivedAt)).ToList();

        if (received.Count == 0)
            return Result.Success(new TurnaroundPercentileReportDto(from, to, 0, []));

        var orderIds = received.Select(o => o.Id).ToList();
        var receivedAt = received.ToDictionary(o => o.Id, o => o.ReceivedAt);

        var verifications = await dbContext.PharmacyVerifications.AsNoTracking()
            .Where(v => orderIds.Contains(v.PharmacyOrderId))
            .Where(v => request.PharmacistUserId == null || v.PharmacistUserId == request.PharmacistUserId)
            .Select(v => new { v.PharmacyOrderId, v.VerifiedAt })
            .ToListAsync(cancellationToken);

        // The FIRST verification per order: a re-verification after an amendment is a new clock, not
        // part of this order's turnaround. Same rule the existing report uses, deliberately.
        var firstVerified = verifications
            .GroupBy(v => v.PharmacyOrderId)
            .ToDictionary(g => g.Key, g => g.Min(v => v.VerifiedAt));

        var dispenses = await dbContext.Dispenses.AsNoTracking()
            .Where(d => orderIds.Contains(d.PharmacyOrderId)
                        && (d.Status == DispenseStatus.Finalized || d.Status == DispenseStatus.PartiallyFinalized))
            .Where(d => request.PharmacistUserId == null || d.DispensedByUserId == request.PharmacistUserId)
            .Select(d => new { d.PharmacyOrderId, d.FinalizedAt })
            .ToListAsync(cancellationToken);

        var firstDispensed = dispenses
            .Where(d => d.FinalizedAt is not null)
            .GroupBy(d => d.PharmacyOrderId)
            .ToDictionary(g => g.Key, g => g.Min(d => d.FinalizedAt!.Value));

        var verificationMinutes = Minutes(firstVerified, receivedAt);
        var dispenseMinutes = Minutes(firstDispensed, receivedAt);

        return Result.Success(new TurnaroundPercentileReportDto(
            from,
            to,
            received.Count,
            [
                Step(TurnaroundSteps.Verification, verificationMinutes, target),
                Step(TurnaroundSteps.Dispense, dispenseMinutes, target),
            ]));
    }

    internal static List<decimal> Minutes(
        Dictionary<Guid, DateTimeOffset> reached, Dictionary<Guid, DateTimeOffset> started) =>
        reached
            .Where(pair => started.ContainsKey(pair.Key))
            .Select(pair => (decimal)(pair.Value - started[pair.Key]).TotalMinutes)
            // A negative duration is a clock or data problem, not a fast order, and averaging it in
            // would quietly flatter every figure on the page.
            .Where(minutes => minutes >= 0)
            .ToList();

    internal static TurnaroundStepDto Step(string step, List<decimal> minutes, int target) =>
        new(
            step,
            minutes.Count,
            PercentileMath.Mean(minutes),
            PercentileMath.At(minutes, 50),
            PercentileMath.At(minutes, 90),
            PercentileMath.At(minutes, 99),
            minutes.Count(m => m <= target),
            target);
}

/// <summary>The step names, in one place so the report and its export cannot disagree about them.</summary>
public static class TurnaroundSteps
{
    public const string Verification = "Verification";
    public const string Dispense = "Dispense";
    public const string ReceivedToFill = "ReceivedToFill";
    public const string FillToCollection = "FillToCollection";
    public const string ReceivedToCollection = "ReceivedToCollection";
}

// ---- The outpatient journey -----------------------------------------------------------------------

public sealed record GetOutpatientTurnaroundQuery(
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    Guid? PharmacyLocationId = null,
    int TargetMinutes = 30) : IQuery<Result<OutpatientTurnaroundReportDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:analytics:read";
}

public sealed class GetOutpatientTurnaroundQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetOutpatientTurnaroundQuery, Result<OutpatientTurnaroundReportDto>>
{
    public async Task<Result<OutpatientTurnaroundReportDto>> Handle(
        GetOutpatientTurnaroundQuery request, CancellationToken cancellationToken)
    {
        var to = request.ToDate ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var from = request.FromDate ?? to.AddDays(-30);

        if (to < from)
        {
            return Result.Failure<OutpatientTurnaroundReportDto>(Error.Validation(
                "Turnaround.BadPeriod", "The end of the period cannot precede its start."));
        }

        var window = new DateWindow(from, to);
        var target = Math.Clamp(request.TargetMinutes, 1, 1440);

        // Anchored on the pharmacy order's ReceivedAt: the prescription itself keeps ValidFrom as a
        // date and no prescribed-at instant, so this is the earliest real timestamp in the journey.
        var prescriptions = await dbContext.OutpatientPrescriptions.AsNoTracking()
            .Select(p => new
            {
                p.Id,
                p.PharmacyOrderId,
                ReceivedAt = dbContext.PharmacyOrders.Where(o => o.Id == p.PharmacyOrderId)
                    .Select(o => (DateTimeOffset?)o.ReceivedAt)
                    .FirstOrDefault(),
                LocationId = dbContext.PharmacyOrders.Where(o => o.Id == p.PharmacyOrderId)
                    .Select(o => o.PharmacyLocationId)
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        // Materialised before the window test: SQLite cannot compare a DateTimeOffset.
        var written = prescriptions
            .Where(p => p.ReceivedAt is { } receivedAt && window.Contains(receivedAt))
            .Where(p => request.PharmacyLocationId == null || p.LocationId == request.PharmacyLocationId)
            .ToList();

        if (written.Count == 0)
            return Result.Success(new OutpatientTurnaroundReportDto(from, to, 0, 0, 0, []));

        var prescriptionIds = written.Select(p => p.Id).ToList();
        var prescribedAt = written.ToDictionary(p => p.Id, p => p.ReceivedAt!.Value);

        // The first fill, because this measures the wait for the medicine rather than the life of a
        // repeat prescription: a refill three months later is a different journey.
        var fills = await dbContext.OutpatientPrescriptionFills.AsNoTracking()
            .Where(f => prescriptionIds.Contains(f.OutpatientPrescriptionId))
            .Select(f => new { f.OutpatientPrescriptionId, f.FilledAt, f.DispenseId })
            .ToListAsync(cancellationToken);

        var firstFill = fills
            .GroupBy(f => f.OutpatientPrescriptionId)
            .ToDictionary(g => g.Key, g => g.OrderBy(f => f.FilledAt).First());

        var dispenseIds = firstFill.Values.Select(f => f.DispenseId).Distinct().ToList();

        // Collection is the hand-over at the counter (HIS-084) -- the step the patient experiences
        // and the one no order-level figure sees.
        var handovers = await dbContext.DispenseHandovers.AsNoTracking()
            .Where(h => dispenseIds.Contains(h.DispenseId))
            .Select(h => new { h.DispenseId, h.HandedOverAt })
            .ToListAsync(cancellationToken);

        var handedOverByDispense = handovers
            .GroupBy(h => h.DispenseId)
            .ToDictionary(g => g.Key, g => g.Min(h => h.HandedOverAt));

        var filledAt = firstFill.ToDictionary(pair => pair.Key, pair => pair.Value.FilledAt);

        var collectedAt = firstFill
            .Where(pair => handedOverByDispense.ContainsKey(pair.Value.DispenseId))
            .ToDictionary(pair => pair.Key, pair => handedOverByDispense[pair.Value.DispenseId]);

        return Result.Success(new OutpatientTurnaroundReportDto(
            from,
            to,
            written.Count,
            filledAt.Count,
            collectedAt.Count,
            [
                // Three steps rather than one total, because the remedies differ: a slow fill is a
                // pharmacy problem and a slow collection is a patient who has not come to the
                // counter yet, and one combined number hides which of the two is happening.
                GetTurnaroundPercentilesQueryHandler.Step(
                    TurnaroundSteps.ReceivedToFill,
                    GetTurnaroundPercentilesQueryHandler.Minutes(filledAt, prescribedAt),
                    target),
                GetTurnaroundPercentilesQueryHandler.Step(
                    TurnaroundSteps.FillToCollection,
                    GetTurnaroundPercentilesQueryHandler.Minutes(collectedAt, filledAt),
                    target),
                GetTurnaroundPercentilesQueryHandler.Step(
                    TurnaroundSteps.ReceivedToCollection,
                    GetTurnaroundPercentilesQueryHandler.Minutes(collectedAt, prescribedAt),
                    target),
            ]));
    }
}
