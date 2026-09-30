using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Pharmacy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Pharmacy.Outpatient;

/// <summary>
/// Advances an outpatient prescription from <c>Active</c> to <c>Expired</c> once its validity window has
/// closed (HIS-210), the way <c>ReleaseExpiredPharmacyReservationsJob</c> sweeps stale holds.
///
/// <para>
/// <b>What this does NOT change, said first because it bounds the whole job.</b> Dispensing is unaffected.
/// The refill gate is <b>date-derived, not status-derived</b> — <c>OutpatientPrescription.RefillBlock</c>
/// returns <c>RefillBlockReason.Expired</c> from <c>if (today &gt; validUntil)</c>, <i>before</i> it looks
/// at the status at all — so a prescription past its window already could not be filled and the pharmacist
/// already saw the right sentence. <b>The date remains the authority; this job must never become a second
/// one.</b>
/// </para>
///
/// <para>
/// <b>What was wrong.</b> <c>Expire()</c> was the only writer of <c>OutpatientPrescriptionStatus.Expired</c>
/// and nothing called it. So the active-prescriptions list, which filters on the stored status, kept every
/// prescription forever after its window closed — a list that grows without bound and shows a pharmacist
/// entries guaranteed to refuse at the counter. And <c>Expired</c> was unreachable in the database: no row
/// could hold it.
/// </para>
///
/// <para>
/// <b>Idempotent by construction.</b> The query selects only <c>Active</c> rows whose window has closed,
/// and <c>Expire()</c> keeps its own <c>if (Status is Active)</c> guard, so a second run in the same day
/// changes nothing and a <c>Completed</c> or <c>Cancelled</c> prescription is never touched.
/// </para>
///
/// <para>
/// <b>Daily rather than hourly</b>, unlike the reservation sweep: a validity window closes on a
/// <see cref="DateOnly"/> boundary, so running more often than once a day could not find anything the
/// previous run missed.
/// </para>
/// </summary>
public sealed class ExpireOutpatientPrescriptionsJob(
    IApplicationDbContext dbContext,
    IDateTimeProvider clock,
    ILogger<ExpireOutpatientPrescriptionsJob> logger)
{
    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var expired = 0;

        try
        {
            var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

            // Bounded in the query rather than filtered in memory: the set of prescriptions grows without
            // limit, and only the closed-window Active ones are this job's business.
            var due = await dbContext.OutpatientPrescriptions
                .Where(p => p.Status == OutpatientPrescriptionStatus.Active && p.ValidUntil < today)
                .ToListAsync(cancellationToken);

            foreach (var prescription in due)
            {
                prescription.Expire();
                expired++;
            }

            await dbContext.SaveChangesAsync(cancellationToken);

            if (expired > 0)
                logger.LogInformation("ExpireOutpatientPrescriptionsJob expired {Count} outpatient prescription(s).", expired);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "ExpireOutpatientPrescriptionsJob failed.");
        }

        return expired;
    }
}
