using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Offboarding.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Offboarding.Queries.ListKnowledgeTransferTasks;

public sealed class ListKnowledgeTransferTasksQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListKnowledgeTransferTasksQuery, Result<IReadOnlyList<KnowledgeTransferTaskDto>>>
{
    public async Task<Result<IReadOnlyList<KnowledgeTransferTaskDto>>> Handle(ListKnowledgeTransferTasksQuery request, CancellationToken cancellationToken)
    {
        var items = await (
            from t in dbContext.KnowledgeTransferTasks.AsNoTracking()
            where t.OffboardingCaseId == request.CaseId
            join e in dbContext.Employees.AsNoTracking() on t.SuccessorEmployeeId equals e.Id into successors
            from e in successors.DefaultIfEmpty()
            orderby t.DueDate
            select new KnowledgeTransferTaskDto(
                t.Id, t.OffboardingCaseId, t.Description, t.SuccessorEmployeeId,
                e == null ? null : e.Name.FirstName + " " + e.Name.LastName,
                t.DueDate, t.Status.ToString(), t.CompletedAt, t.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<KnowledgeTransferTaskDto>>(items);
    }
}
