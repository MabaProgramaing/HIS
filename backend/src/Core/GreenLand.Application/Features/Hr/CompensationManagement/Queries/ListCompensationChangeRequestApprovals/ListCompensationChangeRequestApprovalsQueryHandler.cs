using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CompensationManagement.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Queries.ListCompensationChangeRequestApprovals;

public sealed class ListCompensationChangeRequestApprovalsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCompensationChangeRequestApprovalsQuery, Result<List<CompensationChangeRequestApprovalDto>>>
{
    public async Task<Result<List<CompensationChangeRequestApprovalDto>>> Handle(ListCompensationChangeRequestApprovalsQuery request, CancellationToken cancellationToken)
    {
        var items = await (
            from a in dbContext.CompensationChangeRequestApprovals.AsNoTracking()
            where a.CompensationChangeRequestId == request.CompensationChangeRequestId
            join e in dbContext.Employees.AsNoTracking() on a.ApproverId equals e.Id
            orderby a.DecidedAt
            select new CompensationChangeRequestApprovalDto(
                a.Id, a.CompensationChangeRequestId, a.Stage.ToString(), a.ApproverId, e.Name.FirstName + " " + e.Name.LastName, a.Decision.ToString(), a.Comments, a.DecidedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
