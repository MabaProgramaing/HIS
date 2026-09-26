using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Privileges.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Privileges.Queries.ListPrivilegeRequests;

public sealed class ListPrivilegeRequestsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPrivilegeRequestsQuery, Result<PagedResult<PrivilegeRequestDto>>>
{
    public async Task<Result<PagedResult<PrivilegeRequestDto>>> Handle(ListPrivilegeRequestsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PrivilegeRequests.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(r => r.EmployeeId == request.EmployeeId);

        if (request.Status is not null)
            query = query.Where(r => r.Status == request.Status);

        var joined =
            from r in query
            join e in dbContext.Employees.AsNoTracking() on r.EmployeeId equals e.Id
            join p in dbContext.ClinicalPrivileges.AsNoTracking() on r.ClinicalPrivilegeId equals p.Id
            orderby r.CreatedAt descending, r.Id
            select new { r, e, p };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new PrivilegeRequestDto(
                x.r.Id, x.r.EmployeeId, x.e.Name.FirstName + " " + x.e.Name.LastName, x.r.ClinicalPrivilegeId, x.p.Name, x.r.PrivilegeType.ToString(),
                x.r.Justification, x.r.SupportingEvidence, x.r.Status.ToString(),
                x.r.CurrentApprovalStage == null ? null : x.r.CurrentApprovalStage.ToString(), x.r.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<PrivilegeRequestDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
