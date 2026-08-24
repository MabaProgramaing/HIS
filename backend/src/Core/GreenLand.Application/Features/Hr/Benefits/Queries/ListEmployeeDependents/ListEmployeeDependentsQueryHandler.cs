using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Benefits.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Benefits.Queries.ListEmployeeDependents;

public sealed class ListEmployeeDependentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListEmployeeDependentsQuery, Result<List<EmployeeDependentDto>>>
{
    public async Task<Result<List<EmployeeDependentDto>>> Handle(ListEmployeeDependentsQuery request, CancellationToken cancellationToken)
    {
        var items = await dbContext.EmployeeDependents.AsNoTracking()
            .Where(d => d.EmployeeId == request.EmployeeId)
            .OrderBy(d => d.FullName)
            .Select(d => new EmployeeDependentDto(d.Id, d.EmployeeId, d.FullName, d.Relationship.ToString(), d.DateOfBirth, d.NationalId, d.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
