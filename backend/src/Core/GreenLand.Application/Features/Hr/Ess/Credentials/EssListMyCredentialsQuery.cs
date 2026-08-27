using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Credentials.DTOs;
using GreenLand.Application.Features.Hr.Credentials.Queries.ListCredentials;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Credentials;

public sealed record EssListMyCredentialsQuery(int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<CredentialDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssListMyCredentialsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<EssListMyCredentialsQuery, Result<PagedResult<CredentialDto>>>
{
    public async Task<Result<PagedResult<CredentialDto>>> Handle(EssListMyCredentialsQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<PagedResult<CredentialDto>>(employeeResult.FirstError);

        var query = new ListCredentialsQuery(
            employeeResult.Value.Id, null, null, true, Math.Max(1, request.PageNumber), Math.Clamp(request.PageSize, 1, 100));

        return await new ListCredentialsQueryHandler(dbContext).Handle(query, cancellationToken);
    }
}
