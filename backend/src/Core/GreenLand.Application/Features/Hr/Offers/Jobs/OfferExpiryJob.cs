using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Hr.Offers.Jobs;

/// <summary>
/// Daily Hangfire recurring job (registered in <c>Program.cs</c>) flipping a sent offer to
/// <see cref="OfferStatus.Expired"/> once its <see cref="Offer.ExpiryDate"/> has passed (HIS-212). Ported
/// from <c>ComplianceExceptionExpiryJob</c>.
///
/// <para>
/// <b>What was wrong, and it is not only a reporting problem.</b> <c>Offer.ExpiryDate</c> is validated when
/// the offer is created and then <b>never compared to a date anywhere</b> — it is carried into DTOs and
/// displayed, and nothing reads it as a rule. Meanwhile <c>AcceptOfferCommandHandler</c> gates acceptance on
/// <c>Status != OfferStatus.Sent</c> alone, so <b>a candidate could accept an offer months after it expired</b>
/// and the estate would hire them on its terms.
/// </para>
///
/// <para>
/// <b>Which is why one job fixes several things at once.</b> Once the status is advanced, the existing
/// <c>Status == Sent</c> guards in <c>AcceptOffer</c>, <c>DeclineOffer</c>, <c>ReviseOffer</c> and
/// <c>WithdrawOffer</c> all start giving the right answer with no change to any of them, and
/// <c>GetRecruitmentAnalytics</c> — which measures the offer-response rate from <c>Accepted</c> versus
/// <c>Declined</c> — stops counting an offer nobody ever answered as still open.
/// </para>
/// </summary>
public sealed class OfferExpiryJob(
    IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider, ILogger<OfferExpiryJob> logger)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);

            var lapsed = await dbContext.Offers
                .Where(o => o.Status == OfferStatus.Sent && o.ExpiryDate != null && o.ExpiryDate < today)
                .ToListAsync(cancellationToken);

            if (lapsed.Count == 0)
                return;

            foreach (var offer in lapsed)
                offer.MarkExpired();

            await dbContext.SaveChangesAsync(cancellationToken);

            logger.LogInformation("OfferExpiryJob marked {Count} offer(s) expired.", lapsed.Count);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "OfferExpiryJob failed.");
        }
    }
}
