using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Hr.Positions.Jobs;

/// <summary>Daily Hangfire recurring job (registered in <c>Program.cs</c>) completing the P1
/// gap-analysis "no PositionStatus.Future" finding: opens every <see cref="Position"/> whose
/// <see cref="Position.EffectiveDate"/> has arrived, via <see cref="Position.OpenForHiring"/>.</summary>
public sealed class OpenFuturePositionsJob(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider, ILogger<OpenFuturePositionsJob> logger)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);

            var duePositions = await dbContext.Positions
                .Where(p => p.Status == PositionStatus.Future && p.EffectiveDate != null && p.EffectiveDate <= today)
                .ToListAsync(cancellationToken);

            if (duePositions.Count == 0)
                return;

            foreach (var position in duePositions)
                position.OpenForHiring();

            await dbContext.SaveChangesAsync(cancellationToken);

            logger.LogInformation("OpenFuturePositionsJob opened {Count} future-dated position(s) for hiring.", duePositions.Count);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "OpenFuturePositionsJob failed.");
        }
    }
}
