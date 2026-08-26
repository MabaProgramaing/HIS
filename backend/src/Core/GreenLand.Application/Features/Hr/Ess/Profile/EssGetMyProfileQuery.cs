using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Employees.DTOs;
using GreenLand.Application.Features.Hr.Employees.Queries.GetEmployeeById;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Profile;

/// <summary>
/// ESS (spec §90). Resolves the caller's own employee from <see cref="ICurrentEmployeeResolver"/> --
/// never a client-supplied id -- then reuses <see cref="GetEmployeeByIdQueryHandler"/> directly (composed,
/// not re-dispatched through MediatR, so the underlying <c>hr:employees:read</c> permission the caller may
/// not hold is never checked a second time). Every other Ess*/Mss* handler in this codebase follows this
/// exact shape.
/// </summary>
public sealed record EssGetMyProfileQuery : IQuery<Result<EmployeeDto>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssGetMyProfileQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<EssGetMyProfileQuery, Result<EmployeeDto>>
{
    public async Task<Result<EmployeeDto>> Handle(EssGetMyProfileQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<EmployeeDto>(employeeResult.FirstError);

        return await new GetEmployeeByIdQueryHandler(dbContext, currentUser).Handle(new GetEmployeeByIdQuery(employeeResult.Value.Id), cancellationToken);
    }
}
