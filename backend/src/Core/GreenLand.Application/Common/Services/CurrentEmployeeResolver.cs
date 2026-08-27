using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Common.Services;

public sealed class CurrentEmployeeResolver(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : ICurrentEmployeeResolver
{
    public async Task<Result<Employee>> ResolveCurrentEmployeeAsync(CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Employee>(Error.Unauthorized("Ess.Unauthenticated", "Authentication is required."));

        var employee = await dbContext.Employees.AsNoTracking()
            .FirstOrDefaultAsync(e => e.UserId == userId && !e.IsDeleted, cancellationToken);

        return employee is null
            ? Result.Failure<Employee>(Error.Validation(
                "Ess.NoLinkedEmployee", "Your account is not linked to an employee record."))
            : Result.Success(employee);
    }

    public async Task<Result<ManagerTeamContext>> ResolveManagerTeamAsync(CancellationToken cancellationToken)
    {
        var managerResult = await ResolveCurrentEmployeeAsync(cancellationToken);

        if (managerResult.IsFailure)
            return Result.Failure<ManagerTeamContext>(managerResult.FirstError);

        var manager = managerResult.Value;

        var directReportIds = await dbContext.Employees.AsNoTracking()
            .Where(e => e.CurrentManagerId == manager.Id && !e.IsDeleted)
            .Select(e => e.Id)
            .ToListAsync(cancellationToken);

        return Result.Success(new ManagerTeamContext(manager, directReportIds));
    }
}
