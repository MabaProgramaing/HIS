using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Privileges.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Privileges.Queries.ListEmployeePrivileges;

public sealed class ListEmployeePrivilegesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListEmployeePrivilegesQuery, Result<List<PrivilegeHistoryDto>>>
{
    public async Task<Result<List<PrivilegeHistoryDto>>> Handle(ListEmployeePrivilegesQuery request, CancellationToken cancellationToken)
    {
        var items = await (
            from h in dbContext.PrivilegeHistories.AsNoTracking()
            where h.EmployeeId == request.EmployeeId
            join e in dbContext.Employees.AsNoTracking() on h.EmployeeId equals e.Id
            join p in dbContext.ClinicalPrivileges.AsNoTracking() on h.ClinicalPrivilegeId equals p.Id
            orderby h.EffectiveFrom descending
            select new PrivilegeHistoryDto(
                h.Id, h.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, h.ClinicalPrivilegeId, p.Name, h.PrivilegeRequestId,
                h.Status.ToString(), h.EffectiveFrom, h.EffectiveTo, h.Restrictions, h.Conditions))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
