using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Benefits.DTOs;
using GreenLand.Application.Features.Hr.Benefits.Queries.ListEmployeeDependents;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Benefits;

public sealed record EssListMyDependentsQuery : IQuery<Result<List<EmployeeDependentDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssListMyDependentsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<EssListMyDependentsQuery, Result<List<EmployeeDependentDto>>>
{
    public async Task<Result<List<EmployeeDependentDto>>> Handle(EssListMyDependentsQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<List<EmployeeDependentDto>>(employeeResult.FirstError);

        var query = new ListEmployeeDependentsQuery(employeeResult.Value.Id);

        return await new ListEmployeeDependentsQueryHandler(dbContext).Handle(query, cancellationToken);
    }
}
