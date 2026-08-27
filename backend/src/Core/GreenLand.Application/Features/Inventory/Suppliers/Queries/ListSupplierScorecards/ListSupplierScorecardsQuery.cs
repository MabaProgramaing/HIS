using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Suppliers.DTOs;

namespace GreenLand.Application.Features.Inventory.Suppliers.Queries.ListSupplierScorecards;

/// <summary>Ranking view across all (optionally, only active) suppliers, sorted by OverallScore descending, nulls last.</summary>
public sealed record ListSupplierScorecardsQuery(bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<SupplierScorecardDto>>>, IRequirePermission
{
    public string PermissionCode => "inventory:reports:read";
}
