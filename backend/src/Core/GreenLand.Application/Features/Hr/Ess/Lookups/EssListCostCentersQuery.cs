using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CostCenters.DTOs;
using GreenLand.Application.Features.Hr.CostCenters.Queries.ListCostCenters;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Lookups;

/// <summary>
/// Read-only reference-data lookup composed for ESS forms (submitting an expense claim needs the cost
/// center catalog) -- gated by the coarse <c>hr:ess:access</c> permission rather than the admin-facing
/// <c>hr:cost-centers:read</c> a plain employee shouldn't need, the same composed-handler pattern every
/// other ESS query in this codebase already uses.
/// </summary>
public sealed record EssListCostCentersQuery : IQuery<Result<PagedResult<CostCenterDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssListCostCentersQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<EssListCostCentersQuery, Result<PagedResult<CostCenterDto>>>
{
    public Task<Result<PagedResult<CostCenterDto>>> Handle(EssListCostCentersQuery request, CancellationToken cancellationToken) =>
        new ListCostCentersQueryHandler(dbContext).Handle(new ListCostCentersQuery(PageSize: 200), cancellationToken);
}
