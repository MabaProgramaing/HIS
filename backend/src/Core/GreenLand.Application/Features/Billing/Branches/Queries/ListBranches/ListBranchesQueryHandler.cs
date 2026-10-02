using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Branches.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Branches.Queries.ListBranches;

public sealed class ListBranchesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListBranchesQuery, Result<IReadOnlyList<BranchDto>>>
{
    public async Task<Result<IReadOnlyList<BranchDto>>> Handle(ListBranchesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Branches.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(x => x.IsActive);

        var items = await query
            .OrderBy(x => x.Code)
            .Select(x => new BranchDto(x.Id, x.Code, x.Name, x.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<BranchDto>>(items);
    }
}
