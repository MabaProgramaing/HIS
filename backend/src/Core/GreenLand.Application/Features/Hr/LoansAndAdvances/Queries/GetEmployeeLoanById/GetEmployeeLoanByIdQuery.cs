using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LoansAndAdvances.DTOs;

namespace GreenLand.Application.Features.Hr.LoansAndAdvances.Queries.GetEmployeeLoanById;

public sealed record GetEmployeeLoanByIdQuery(Guid Id) : IQuery<Result<EmployeeLoanDto>>, IRequirePermission
{
    public string PermissionCode => "hr:loans:read";
}
