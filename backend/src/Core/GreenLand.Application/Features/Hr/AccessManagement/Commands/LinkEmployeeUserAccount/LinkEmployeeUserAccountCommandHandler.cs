using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.AppUsers.Specifications;
using GreenLand.Application.Features.Shared.Roles.Specifications;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.AccessManagement.Commands.LinkEmployeeUserAccount;

/// <summary>
/// HR-admin action linking an existing Identity <see cref="AppUser"/> to an <see cref="Employee"/> so
/// that user can authenticate as that employee for ESS/MSS (spec §96). Also grants the caller the
/// baseline "Employee" role (holding <c>hr:ess:access</c>) in the same save -- reuses the existing
/// role-assignment/audit mechanism's shape rather than reimplementing it from scratch.
/// </summary>
public sealed class LinkEmployeeUserAccountCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IAuditService auditService)
    : IRequestHandler<LinkEmployeeUserAccountCommand, Result>
{
    public const string EssBaselineRoleName = "Employee";

    public async Task<Result> Handle(LinkEmployeeUserAccountCommand request, CancellationToken cancellationToken)
    {
        var employee = await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken);

        if (employee is null)
            return Result.Failure(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        if (employee.UserId is { } existingUserId && existingUserId != request.UserId)
        {
            return Result.Failure(Error.Conflict(
                "Employee.AlreadyLinked", "This employee is already linked to a different user account. Unlink it first."));
        }

        var userAlreadyLinkedElsewhere = await dbContext.Employees.AsNoTracking()
            .AnyAsync(e => e.UserId == request.UserId && e.Id != request.EmployeeId, cancellationToken);

        if (userAlreadyLinkedElsewhere)
            return Result.Failure(Error.Conflict("AppUser.AlreadyLinked", "This user account is already linked to another employee."));

        var user = await unitOfWork.Repository<AppUser>().FirstOrDefaultAsync(
            new AppUserByIdSpec(request.UserId, includeRoles: true, tracked: true), cancellationToken);

        if (user is null)
            return Result.Failure(Error.NotFound("AppUser.NotFound", $"App user '{request.UserId}' was not found."));

        var essRole = await unitOfWork.Repository<Role>().FirstOrDefaultAsync(
            new RoleByNameSpec(EssBaselineRoleName, tracked: true), cancellationToken);

        if (essRole is null)
        {
            return Result.Failure(Error.Failure(
                "Role.NotSeeded", $"The baseline '{EssBaselineRoleName}' role has not been seeded."));
        }

        employee.LinkUserAccount(request.UserId);
        unitOfWork.Repository<Employee>().Update(employee);

        user.AssignRole(essRole);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            AuditEventTypes.RoleAssigned, AuditResults.Success,
            actorUserId: currentUser.UserId, actorUsername: currentUser.Username, subjectUserId: user.Id,
            metadata: $"{{\"roleName\":\"{essRole.Name}\",\"linkedEmployeeId\":\"{employee.Id}\"}}", cancellationToken: cancellationToken);

        return Result.Success();
    }
}
