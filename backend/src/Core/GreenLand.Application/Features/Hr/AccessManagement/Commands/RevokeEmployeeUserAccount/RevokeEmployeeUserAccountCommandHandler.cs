using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.AppUsers.Commands.SetAppUserActiveStatus;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.AccessManagement.Commands.RevokeEmployeeUserAccount;

public sealed class RevokeEmployeeUserAccountCommandHandler(
    IUnitOfWork unitOfWork, ICurrentUserService currentUser, IAuditService auditService)
    : IRequestHandler<RevokeEmployeeUserAccountCommand, Result>
{
    public async Task<Result> Handle(RevokeEmployeeUserAccountCommand request, CancellationToken cancellationToken)
    {
        var employee = await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken);

        if (employee is null)
            return Result.Failure(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        if (employee.UserId is not { } userId)
            return Result.Failure(Error.Validation("Employee.NotLinked", "This employee has no linked user account to revoke."));

        var deactivateHandler = new SetAppUserActiveStatusCommandHandler(unitOfWork, currentUser, auditService);
        return await deactivateHandler.Handle(new SetAppUserActiveStatusCommand(userId, false), cancellationToken);
    }
}
