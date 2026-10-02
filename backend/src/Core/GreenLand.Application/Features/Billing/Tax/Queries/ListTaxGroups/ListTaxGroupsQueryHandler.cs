using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Tax.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Tax.Queries.ListTaxGroups;

public sealed class ListTaxGroupsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListTaxGroupsQuery, Result<IReadOnlyList<TaxGroupDto>>>
{
    public async Task<Result<IReadOnlyList<TaxGroupDto>>> Handle(ListTaxGroupsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.TaxGroups.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(g => g.IsActive);

        var groups = await query.OrderBy(g => g.Code).ToListAsync(cancellationToken);
        var groupIds = groups.Select(g => g.Id).ToList();

        var members = await dbContext.TaxGroupMembers.AsNoTracking()
            .Where(m => groupIds.Contains(m.TaxGroupId))
            .ToListAsync(cancellationToken);

        var taxCodeIds = members.Select(m => m.TaxCodeId).Distinct().ToList();
        var taxCodesById = await dbContext.TaxCodes.AsNoTracking()
            .Where(t => taxCodeIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, cancellationToken);

        var membersByGroup = members.GroupBy(m => m.TaxGroupId).ToDictionary(g => g.Key, g => g.OrderBy(m => m.SortOrder).ToList());

        var dtos = groups
            .Select(g => new TaxGroupDto(
                g.Id, g.Code, g.Name, g.IsActive,
                membersByGroup.GetValueOrDefault(g.Id, [])
                    .Select(m => new TaxGroupMemberDto(m.Id, m.TaxCodeId, taxCodesById[m.TaxCodeId].Code, taxCodesById[m.TaxCodeId].Rate, m.SortOrder, m.IsCompound))
                    .ToList()))
            .ToList();

        return Result.Success<IReadOnlyList<TaxGroupDto>>(dtos);
    }
}
