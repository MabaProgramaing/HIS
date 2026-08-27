using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Employees.Queries.ListEmployeeDirectory;

public sealed class ListEmployeeDirectoryQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListEmployeeDirectoryQuery, Result<IReadOnlyList<EmployeeDirectoryEntryDto>>>
{
    public async Task<Result<IReadOnlyList<EmployeeDirectoryEntryDto>>> Handle(
        ListEmployeeDirectoryQuery request, CancellationToken cancellationToken)
    {
        var entries = await dbContext.Employees.AsNoTracking()
            .Where(e => e.IsActive)
            .OrderBy(e => e.Name.LastName).ThenBy(e => e.Name.FirstName)
            .Select(e => new EmployeeDirectoryEntryDto(
                e.Id,
                e.EmployeeNumber,
                e.Name.MiddleName == null
                    ? e.Name.FirstName + " " + e.Name.LastName
                    : e.Name.FirstName + " " + e.Name.MiddleName + " " + e.Name.LastName))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<EmployeeDirectoryEntryDto>>(entries);
    }
}
