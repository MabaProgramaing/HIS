using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Contracts.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Contracts.Queries.ListContracts;

public sealed record ListContractsQuery(
    Guid? EmployeeId = null,
    ContractStatus? Status = null,
    ContractType? ContractType = null,
    int PageNumber = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<ContractDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:contracts:read";
}
