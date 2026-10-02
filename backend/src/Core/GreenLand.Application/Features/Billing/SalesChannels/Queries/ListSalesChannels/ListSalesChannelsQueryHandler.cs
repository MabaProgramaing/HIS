using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.SalesChannels.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesChannels.Queries.ListSalesChannels;

public sealed class ListSalesChannelsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSalesChannelsQuery, Result<IReadOnlyList<SalesChannelDto>>>
{
    public async Task<Result<IReadOnlyList<SalesChannelDto>>> Handle(ListSalesChannelsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.SalesChannels.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(x => x.IsActive);

        var items = await query
            .OrderBy(x => x.Code)
            .Select(x => new SalesChannelDto(x.Id, x.Code, x.Name, x.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<SalesChannelDto>>(items);
    }
}
