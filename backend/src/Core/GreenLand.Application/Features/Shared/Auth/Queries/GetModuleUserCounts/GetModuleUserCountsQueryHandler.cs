using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Shared.Auth.Queries.GetModuleUserCounts;

public sealed class GetModuleUserCountsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetModuleUserCountsQuery, Result<IReadOnlyList<ModuleUserCountDto>>>
{
    private const string ModulePrefix = "module:";

    public async Task<Result<IReadOnlyList<ModuleUserCountDto>>> Handle(GetModuleUserCountsQuery request, CancellationToken cancellationToken)
    {
        // A user reaches a module through any of their roles, so a (user, module) pair is counted once
        // however many of their roles grant it. The pairs are bounded by users x modules (a handful of
        // modules), so the database returns them distinct and the counting happens here.
        var grants = await dbContext.AppUsers
            .AsNoTracking()
            .Where(u => u.IsActive)
            .SelectMany(u => u.Roles, (u, r) => new { UserId = u.Id, Role = r })
            .SelectMany(x => x.Role.Permissions, (x, p) => new { x.UserId, p.Code })
            .Where(g => g.Code.StartsWith(ModulePrefix))
            .Distinct()
            .ToListAsync(cancellationToken);

        IReadOnlyList<ModuleUserCountDto> counts = grants
            .GroupBy(g => g.Code)
            .Select(g => new ModuleUserCountDto(g.Key[ModulePrefix.Length..], g.Count()))
            .OrderBy(c => c.ModuleCode, StringComparer.Ordinal)
            .ToList();

        return Result.Success(counts);
    }
}
