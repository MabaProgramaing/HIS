using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LoansAndAdvances.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.LoansAndAdvances.Queries.ListEmployeeLoans;

public sealed record ListEmployeeLoansQuery(Guid? EmployeeId, LoanStatus? Status, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<EmployeeLoanDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:loans:read";
}
