using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.LoansAndAdvances.Commands.CreateEmployeeLoan;

public sealed record CreateEmployeeLoanCommand(
    Guid EmployeeId, LoanType LoanType, decimal Principal, decimal? InterestRate, int NumberOfInstallments, DateOnly StartDate, string? Reason)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:loans:write";
}
