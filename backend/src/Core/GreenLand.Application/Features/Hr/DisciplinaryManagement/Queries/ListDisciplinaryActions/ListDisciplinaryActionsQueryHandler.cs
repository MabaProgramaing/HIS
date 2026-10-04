using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.DisciplinaryManagement.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Queries.ListDisciplinaryActions;

public sealed class ListDisciplinaryActionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListDisciplinaryActionsQuery, Result<List<DisciplinaryActionDto>>>
{
    public async Task<Result<List<DisciplinaryActionDto>>> Handle(ListDisciplinaryActionsQuery request, CancellationToken cancellationToken)
    {
        var items = await dbContext.DisciplinaryActions.AsNoTracking()
            .Where(a => a.CaseId == request.CaseId)
            .OrderBy(a => a.CreatedAt)
            .Select(a => new DisciplinaryActionDto(
                a.Id,
                a.CaseId,
                a.ActionType.ToString(),
                a.Description,
                a.SuspensionStartDate,
                a.SuspensionEndDate,
                a.Status.ToString(),
                a.HrApprovedBy,
                a.HrApprovedByUserId,
                a.HrApprovedAt,
                a.HrRejectionReason,
                a.IssuedAt,
                a.AppealReason,
                a.AppealFiledAt,
                a.AppealOutcome == null ? null : a.AppealOutcome.ToString(),
                a.AppealNotes,
                a.AppealResolvedAt,
                a.AcknowledgedBy,
                a.AcknowledgedByEmployeeId,
                a.AcknowledgementRecordedByUserId,
                a.AcknowledgedAt,
                a.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
