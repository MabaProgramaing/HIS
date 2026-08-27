using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Contracts.DTOs;
using GreenLand.Application.Features.Hr.Contracts.Queries.ListContracts;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Contracts;

public sealed record EssListMyContractsQuery(int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<ContractDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssListMyContractsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<EssListMyContractsQuery, Result<PagedResult<ContractDto>>>
{
    public async Task<Result<PagedResult<ContractDto>>> Handle(EssListMyContractsQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<PagedResult<ContractDto>>(employeeResult.FirstError);

        var query = new ListContractsQuery(
            employeeResult.Value.Id, null, null, Math.Max(1, request.PageNumber), Math.Clamp(request.PageSize, 1, 100));

        return await new ListContractsQueryHandler(dbContext).Handle(query, cancellationToken);
    }
}
