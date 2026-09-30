using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Branches.DTOs;

namespace GreenLand.Application.Features.Billing.Branches.Queries.ListBranches;

public sealed record ListBranchesQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<BranchDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:branches:read";
}
