using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Hr.WorkAuthorizations.Jobs;

/// <summary>
/// Daily Hangfire recurring job (registered in <c>Program.cs</c>) flipping a current work authorization to
/// <see cref="WorkAuthorizationStatus.Expired"/> once its <see cref="WorkAuthorization.ExpirationDate"/> has
/// passed (HIS-212). Ported from <c>ComplianceExceptionExpiryJob</c>, the estate's worked example.
///
/// <para>
/// <b>Why this one earns a job, when three of its siblings did not.</b> The stored status is queried, and
/// queried for the answer "is this person authorised to work here": <c>GetDataQualityDashboard</c> counts
/// employees who have <b>no</b> current authorization with <c>Status == Active</c>, as a compliance finding.
/// While a lapsed permit keeps reading <c>Active</c>, <b>that check silently passes for someone whose right
/// to work has expired</b> — the one thing it exists to catch.
/// </para>
///
/// <para>
/// <b>And nothing downstream is harmed by the flip</b>, which is the other half of the decision.
/// <c>RenewWorkAuthorizationCommandHandler</c> already accepts a prior authorization that is
/// <c>Active or Expired</c>, so renewal keeps working; <c>GetExpiringWorkAuthorizations</c> and
/// <c>WorkAuthorizationExpiryNotificationJob</c> both bound by a forward date window, so neither loses a row
/// it was showing. Compare <see cref="Domain.Entities.Hr.EmploymentContract"/>, where the same flip would
/// stop somebody's salary — see the HIS-212 LOG entry for the per-entity table.
/// </para>
///
/// <para>
/// <c>IsCurrentVersion</c> is in the filter because every consumer query has it: a superseded version is not
/// what any compliance read looks at, and its status records what happened to it rather than whether it is
/// in force.
/// </para>
/// </summary>
public sealed class WorkAuthorizationExpiryJob(
    IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider, ILogger<WorkAuthorizationExpiryJob> logger)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);

            var lapsed = await dbContext.WorkAuthorizations
                .Where(w => w.IsCurrentVersion
                            && w.Status == WorkAuthorizationStatus.Active
                            && w.ExpirationDate != null
                            && w.ExpirationDate < today)
                .ToListAsync(cancellationToken);

            if (lapsed.Count == 0)
                return;

            foreach (var authorization in lapsed)
                authorization.MarkExpired();

            await dbContext.SaveChangesAsync(cancellationToken);

            logger.LogInformation(
                "WorkAuthorizationExpiryJob marked {Count} work authorization(s) expired.", lapsed.Count);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "WorkAuthorizationExpiryJob failed.");
        }
    }
}
