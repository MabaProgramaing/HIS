using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PayrollRuns.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Queries.ListPayrollRunApprovals;

public sealed class ListPayrollRunApprovalsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPayrollRunApprovalsQuery, Result<List<PayrollRunApprovalDto>>>
{
    public async Task<Result<List<PayrollRunApprovalDto>>> Handle(ListPayrollRunApprovalsQuery request, CancellationToken cancellationToken)
    {
        var items = await (
            from a in dbContext.PayrollRunApprovals.AsNoTracking()
            where a.PayrollRunId == request.PayrollRunId
            join e in dbContext.Employees.AsNoTracking() on a.ApproverId equals e.Id
            orderby a.DecidedAt
            select new PayrollRunApprovalDto(
                a.Id, a.PayrollRunId, a.Stage.ToString(), a.ApproverId, e.Name.FirstName + " " + e.Name.LastName, a.Decision.ToString(), a.Comments, a.DecidedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
