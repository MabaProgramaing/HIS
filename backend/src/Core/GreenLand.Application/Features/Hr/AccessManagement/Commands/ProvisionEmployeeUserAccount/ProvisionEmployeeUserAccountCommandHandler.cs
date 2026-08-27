using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.AccessManagement.Commands.LinkEmployeeUserAccount;
using GreenLand.Application.Features.Shared.AppUsers.Commands.CreateAppUser;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.AccessManagement.Commands.ProvisionEmployeeUserAccount;

/// <summary>
/// Note: does NOT wrap itself in <see cref="IUnitOfWork.ExecuteInTransactionAsync"/> -- every plain
/// <c>ICommand</c> (this one included) already runs inside an outer transaction opened by
/// <c>TransactionBehavior</c> in the MediatR pipeline; calling ExecuteInTransactionAsync again here
/// would try to begin a second transaction on the same connection and throw. Atomicity across the
/// account-creation and employee-link steps below is provided by that outer transaction instead.
/// </summary>
public sealed class ProvisionEmployeeUserAccountCommandHandler(IUnitOfWork unitOfWork, IPasswordHasher passwordHasher)
    : IRequestHandler<ProvisionEmployeeUserAccountCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ProvisionEmployeeUserAccountCommand request, CancellationToken cancellationToken)
    {
        var employee = await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken);

        if (employee is null)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        if (employee.UserId is not null)
            return Result.Failure<Guid>(Error.Conflict("Employee.AlreadyLinked", "This employee already has a linked user account."));

        var email = employee.WorkEmail ?? employee.PersonalEmail;

        if (email is null)
        {
            return Result.Failure<Guid>(Error.Validation(
                "Employee.NoEmailOnFile", "This employee has no work or personal email on file; cannot provision an account."));
        }

        var createUserHandler = new CreateAppUserCommandHandler(unitOfWork, passwordHasher);

        var createResult = await createUserHandler.Handle(
            new CreateAppUserCommand(
                request.Username, request.Password, employee.Name.FirstName, employee.Name.LastName, email,
                employee.MobileNumber ?? employee.PhoneNumber, [LinkEmployeeUserAccountCommandHandler.EssBaselineRoleName]),
            cancellationToken);

        if (createResult.IsFailure)
            return Result.Failure<Guid>(createResult.Errors);

        employee.LinkUserAccount(createResult.Value);
        unitOfWork.Repository<Employee>().Update(employee);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(createResult.Value);
    }
}
