using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Requisitions.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Requisitions.Queries.ListRequisitionApprovals;

public sealed class ListRequisitionApprovalsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListRequisitionApprovalsQuery, Result<List<RequisitionApprovalDto>>>
{
    public async Task<Result<List<RequisitionApprovalDto>>> Handle(ListRequisitionApprovalsQuery request, CancellationToken cancellationToken)
    {
        var items = await (
            from a in dbContext.RequisitionApprovals.AsNoTracking()
            where a.RequisitionId == request.RequisitionId
            join e in dbContext.Employees.AsNoTracking() on a.ApproverId equals e.Id
            orderby a.DecidedAt
            select new RequisitionApprovalDto(
                a.Id, a.RequisitionId, a.Stage.ToString(), a.ApproverId, e.Name.FirstName + " " + e.Name.LastName,
                a.Decision.ToString(), a.Comments, a.DecidedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
