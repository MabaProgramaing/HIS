using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Privileges.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Privileges.Queries.ListPrivilegeApprovals;

public sealed class ListPrivilegeApprovalsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPrivilegeApprovalsQuery, Result<List<PrivilegeApprovalDto>>>
{
    public async Task<Result<List<PrivilegeApprovalDto>>> Handle(ListPrivilegeApprovalsQuery request, CancellationToken cancellationToken)
    {
        var items = await (
            from a in dbContext.PrivilegeApprovals.AsNoTracking()
            where a.PrivilegeRequestId == request.PrivilegeRequestId
            join e in dbContext.Employees.AsNoTracking() on a.ApproverId equals e.Id
            orderby a.DecidedAt
            select new PrivilegeApprovalDto(
                a.Id, a.PrivilegeRequestId, a.Stage.ToString(), a.ApproverId, e.Name.FirstName + " " + e.Name.LastName, a.Decision.ToString(), a.Comments, a.DecidedAt,
                a.CommitteeDecisionId))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
