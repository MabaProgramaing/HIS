using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Employees.Commands.LinkEmployeeAppUser;

public sealed class LinkEmployeeAppUserCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext)
    : IRequestHandler<LinkEmployeeAppUserCommand, Result>
{
    public async Task<Result> Handle(LinkEmployeeAppUserCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Employee>();
        var employee = await repository.GetByIdAsync(request.EmployeeId, cancellationToken);
        if (employee is null)
            return Result.Failure(Error.NotFound(
                "Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        if (request.AppUserId is { } appUserId)
        {
            var userExists = await dbContext.AppUsers.AsNoTracking()
                .AnyAsync(u => u.Id == appUserId, cancellationToken);
            if (!userExists)
                return Result.Failure(Error.NotFound(
                    "AppUser.NotFound", $"App user '{appUserId}' was not found."));

            var alreadyLinked = await dbContext.Employees.AsNoTracking()
                .AnyAsync(e => e.AppUserId == appUserId && e.Id != request.EmployeeId, cancellationToken);
            if (alreadyLinked)
                return Result.Failure(Error.Conflict(
                    "Employee.AppUserAlreadyLinked", "That app user is already linked to another employee."));
        }

        employee.LinkAppUser(request.AppUserId);
        repository.Update(employee);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
