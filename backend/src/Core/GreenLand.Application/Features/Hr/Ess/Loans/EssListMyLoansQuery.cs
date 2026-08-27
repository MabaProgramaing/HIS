using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LoansAndAdvances.DTOs;
using GreenLand.Application.Features.Hr.LoansAndAdvances.Queries.ListEmployeeLoans;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Loans;

public sealed record EssListMyLoansQuery(LoanStatus? Status = null, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<EmployeeLoanDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssListMyLoansQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<EssListMyLoansQuery, Result<PagedResult<EmployeeLoanDto>>>
{
    public async Task<Result<PagedResult<EmployeeLoanDto>>> Handle(EssListMyLoansQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<PagedResult<EmployeeLoanDto>>(employeeResult.FirstError);

        var query = new ListEmployeeLoansQuery(
            employeeResult.Value.Id, request.Status, Math.Max(1, request.PageNumber), Math.Clamp(request.PageSize, 1, 100));

        return await new ListEmployeeLoansQueryHandler(dbContext).Handle(query, cancellationToken);
    }
}
