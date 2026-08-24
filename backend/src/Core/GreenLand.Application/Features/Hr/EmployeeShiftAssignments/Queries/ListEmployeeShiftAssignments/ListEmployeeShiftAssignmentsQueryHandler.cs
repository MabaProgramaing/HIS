using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.EmployeeShiftAssignments.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.EmployeeShiftAssignments.Queries.ListEmployeeShiftAssignments;

public sealed class ListEmployeeShiftAssignmentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListEmployeeShiftAssignmentsQuery, Result<List<EmployeeShiftAssignmentDto>>>
{
    public async Task<Result<List<EmployeeShiftAssignmentDto>>> Handle(ListEmployeeShiftAssignmentsQuery request, CancellationToken cancellationToken)
    {
        var items = await (
            from a in dbContext.EmployeeShiftAssignments.AsNoTracking()
            where a.EmployeeId == request.EmployeeId
            join e in dbContext.Employees.AsNoTracking() on a.EmployeeId equals e.Id
            join s in dbContext.Shifts.AsNoTracking() on a.ShiftId equals s.Id
            orderby a.EffectiveFrom descending
            select new EmployeeShiftAssignmentDto(
                a.Id, a.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, a.ShiftId, s.Code, s.Name, a.EffectiveFrom, a.EffectiveTo))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
