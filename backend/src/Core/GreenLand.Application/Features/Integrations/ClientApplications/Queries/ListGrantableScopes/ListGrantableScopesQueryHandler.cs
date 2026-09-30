using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Integrations.ClientApplications.Queries.ListGrantableScopes;

public sealed class ListGrantableScopesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListGrantableScopesQuery, Result<IReadOnlyList<GrantableScopeDto>>>
{
    public async Task<Result<IReadOnlyList<GrantableScopeDto>>> Handle(ListGrantableScopesQuery request, CancellationToken cancellationToken)
    {
        var permissions = await dbContext.Permissions.AsNoTracking()
            .Where(p => p.Code.StartsWith(IntegrationScopes.BillingPrefix))
            .OrderBy(p => p.Code)
            .ToListAsync(cancellationToken);

        var scopes = permissions
            .Where(p => IntegrationScopes.IsGrantable(p.Code))
            .Select(p => new GrantableScopeDto(p.Code, p.Description))
            .ToList();

        return Result.Success<IReadOnlyList<GrantableScopeDto>>(scopes);
    }
}
