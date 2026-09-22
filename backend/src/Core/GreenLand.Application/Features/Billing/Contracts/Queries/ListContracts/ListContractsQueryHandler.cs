using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Contracts.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Contracts.Queries.ListContracts;

public sealed class ListContractsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListContractsQuery, Result<IReadOnlyList<ContractDto>>>
{
    public async Task<Result<IReadOnlyList<ContractDto>>> Handle(ListContractsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Contracts.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(x => x.IsActive);

        var items = await query
            .OrderBy(x => x.Code)
            .Select(x => new ContractDto(x.Id, x.Code, x.Name, x.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<ContractDto>>(items);
    }
}
