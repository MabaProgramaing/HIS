using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CompensationManagement.DTOs;
using GreenLand.Application.Features.Workflow.Integration.HrCompensation;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Queries.GetCompensationChangeRequestById;

/// <summary>
/// CurrentStage is derived from the active shared-platform WorkflowInstance's current step name -- the
/// platform owns step progression, this module no longer stores its own stage enum.
/// </summary>
public sealed class GetCompensationChangeRequestByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetCompensationChangeRequestByIdQuery, Result<CompensationChangeRequestDto>>
{
    public async Task<Result<CompensationChangeRequestDto>> Handle(GetCompensationChangeRequestByIdQuery request, CancellationToken cancellationToken)
    {
        var row = await (
            from r in dbContext.CompensationChangeRequests.AsNoTracking()
            where r.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on r.EmployeeId equals e.Id
            select new { Request = r, EmployeeName = e.Name.FirstName + " " + e.Name.LastName })
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null)
            return Result.Failure<CompensationChangeRequestDto>(Error.NotFound("CompensationChangeRequest.NotFound", $"Compensation change request '{request.Id}' was not found."));

        string? currentStepName = null;
        if (row.Request.Status == CompensationRequestStatus.Pending)
        {
            var stepNames = await CompensationWorkflowStepNameResolver.ResolveAsync(dbContext, [row.Request.Id], cancellationToken);
            stepNames.TryGetValue(row.Request.Id, out currentStepName);
        }

        var dto = new CompensationChangeRequestDto(
            row.Request.Id, row.Request.EmployeeId, row.EmployeeName, row.Request.ChangeType.ToString(),
            row.Request.CurrentSalary, row.Request.ProposedSalary, row.Request.EffectiveDate, row.Request.Justification,
            row.Request.PerformanceScore, row.Request.DepartmentBudgetAmount, row.Request.Status.ToString(), currentStepName,
            row.Request.RejectionReason, row.Request.CancelledReason, row.Request.ResultingContractId, row.Request.CreatedAt);

        return Result.Success(dto);
    }
}
