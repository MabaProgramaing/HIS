using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ResignationRequests.DTOs;
using GreenLand.Application.Features.Hr.ResignationRequests.Queries.ListResignationRequests;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Resignation;

public sealed record EssListMyResignationRequestsQuery : IQuery<Result<IReadOnlyList<ResignationRequestDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssListMyResignationRequestsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<EssListMyResignationRequestsQuery, Result<IReadOnlyList<ResignationRequestDto>>>
{
    public async Task<Result<IReadOnlyList<ResignationRequestDto>>> Handle(EssListMyResignationRequestsQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<IReadOnlyList<ResignationRequestDto>>(employeeResult.FirstError);

        var query = new ListResignationRequestsQuery(employeeResult.Value.Id, null);

        return await new ListResignationRequestsQueryHandler(dbContext).Handle(query, cancellationToken);
    }
}
