using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.AccessManagement.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.AccessManagement.Queries.GetEmployeeAccessStatus;

public sealed class GetEmployeeAccessStatusQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetEmployeeAccessStatusQuery, Result<EmployeeAccessStatusDto>>
{
    public async Task<Result<EmployeeAccessStatusDto>> Handle(GetEmployeeAccessStatusQuery request, CancellationToken cancellationToken)
    {
        var employee = await dbContext.Employees.AsNoTracking()
            .Where(e => e.Id == request.EmployeeId)
            .Select(e => new { e.Id, e.UserId })
            .FirstOrDefaultAsync(cancellationToken);

        if (employee is null)
            return Result.Failure<EmployeeAccessStatusDto>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        if (employee.UserId is null)
            return Result.Success(new EmployeeAccessStatusDto(employee.Id, null, null, null));

        var user = await dbContext.AppUsers.AsNoTracking()
            .Where(u => u.Id == employee.UserId)
            .Select(u => new { u.Id, u.Username, u.IsActive })
            .FirstOrDefaultAsync(cancellationToken);

        return Result.Success(new EmployeeAccessStatusDto(employee.Id, employee.UserId, user?.Username, user?.IsActive));
    }
}
