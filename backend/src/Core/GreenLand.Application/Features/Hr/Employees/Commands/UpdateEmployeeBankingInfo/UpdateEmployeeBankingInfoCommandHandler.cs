using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Employees.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Employees.Commands.UpdateEmployeeBankingInfo;

/// <summary>
/// Banking details are sensitive PII (spec §124), so this command's existing <c>hr:employees:write</c>
/// pipeline gate (shared with every other profile edit) is not enough on its own -- <c>IRequirePermission</c>
/// only supports one permission code per request, so the second check is an explicit guard-then-fail here
/// rather than forcing the single-permission pipeline into something it wasn't built for.
/// </summary>
public sealed class UpdateEmployeeBankingInfoCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    : IRequestHandler<UpdateEmployeeBankingInfoCommand, Result>
{
    public async Task<Result> Handle(UpdateEmployeeBankingInfoCommand request, CancellationToken cancellationToken)
    {
        if (!currentUser.HasPermission(EmployeeDto.PiiPermissionCode))
        {
            return Result.Failure(Error.Forbidden(
                "Auth.Forbidden", $"Missing required permission '{EmployeeDto.PiiPermissionCode}'."));
        }

        var repository = unitOfWork.Repository<Employee>();
        var employee = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (employee is null)
            return Result.Failure(Error.NotFound("Employee.NotFound", $"Employee '{request.Id}' was not found."));

        employee.UpdateBankingInfo(request.BankName, request.BankAccountNumber, request.Iban);

        repository.Update(employee);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
