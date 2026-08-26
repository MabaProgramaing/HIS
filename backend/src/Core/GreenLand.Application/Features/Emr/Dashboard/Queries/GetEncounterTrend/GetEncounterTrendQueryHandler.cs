using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Dashboard.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Dashboard.Queries.GetEncounterTrend;

/// <summary>
/// Encounters-started-per-day for the dashboard trend chart, zero-filled so quiet days still
/// appear. Start times are materialized before bucketing -- DateTimeOffset range comparisons
/// don't translate on the SQLite test provider (see GetConsumptionTrendQueryHandler).
/// </summary>
public sealed class GetEncounterTrendQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetEncounterTrendQuery, Result<EncounterTrendDto>>
{
    public async Task<Result<EncounterTrendDto>> Handle(GetEncounterTrendQuery request, CancellationToken cancellationToken)
    {
        var daysBack = request.DaysBack is < 1 or > 90 ? 14 : request.DaysBack;
        var firstDay = DateOnly.FromDateTime(DateTimeOffset.UtcNow.UtcDateTime.Date).AddDays(-(daysBack - 1));

        var startedTimes = await dbContext.Encounters.AsNoTracking()
            .Select(e => e.StartedAt)
            .ToListAsync(cancellationToken);

        var countsByDay = startedTimes
            .Select(startedAt => DateOnly.FromDateTime(startedAt.UtcDateTime.Date))
            .Where(day => day >= firstDay)
            .GroupBy(day => day)
            .ToDictionary(group => group.Key, group => group.Count());

        var points = Enumerable.Range(0, daysBack)
            .Select(offset => firstDay.AddDays(offset))
            .Select(day => new EncounterTrendPointDto(day, countsByDay.GetValueOrDefault(day)))
            .ToList();

        return Result.Success(new EncounterTrendDto(points));
    }
}
