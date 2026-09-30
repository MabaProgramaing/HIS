using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Contracts.DTOs;

namespace GreenLand.Application.Features.Billing.Contracts.Queries.ListContracts;

public sealed record ListContractsQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<ContractDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:contracts:read";
}
