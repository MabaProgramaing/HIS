using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Contracts.DTOs;

namespace GreenLand.Application.Features.Hr.Contracts.Queries.GetContractById;

public sealed record GetContractByIdQuery(Guid Id) : IQuery<Result<ContractDto>>, IRequirePermission
{
    public string PermissionCode => "hr:contracts:read";
}
