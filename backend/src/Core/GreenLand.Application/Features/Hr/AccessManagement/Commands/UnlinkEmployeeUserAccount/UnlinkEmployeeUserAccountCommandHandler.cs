using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.AccessManagement.Commands.UnlinkEmployeeUserAccount;

public sealed class UnlinkEmployeeUserAccountCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UnlinkEmployeeUserAccountCommand, Result>
{
    public async Task<Result> Handle(UnlinkEmployeeUserAccountCommand request, CancellationToken cancellationToken)
    {
        var employee = await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken);

        if (employee is null)
            return Result.Failure(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        if (employee.UserId is null)
            return Result.Failure(Error.Validation("Employee.NotLinked", "This employee has no linked user account."));

        employee.UnlinkUserAccount();
        unitOfWork.Repository<Employee>().Update(employee);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
