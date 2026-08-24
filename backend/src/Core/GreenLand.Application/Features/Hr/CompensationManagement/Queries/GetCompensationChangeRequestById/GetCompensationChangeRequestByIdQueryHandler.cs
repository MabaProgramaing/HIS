using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CompensationManagement.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Queries.GetCompensationChangeRequestById;

public sealed class GetCompensationChangeRequestByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetCompensationChangeRequestByIdQuery, Result<CompensationChangeRequestDto>>
{
    public async Task<Result<CompensationChangeRequestDto>> Handle(GetCompensationChangeRequestByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from r in dbContext.CompensationChangeRequests.AsNoTracking()
            where r.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on r.EmployeeId equals e.Id
            select new CompensationChangeRequestDto(
                r.Id, r.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, r.ChangeType.ToString(),
                r.CurrentSalary, r.ProposedSalary, r.EffectiveDate, r.Justification, r.PerformanceScore,
                r.DepartmentBudgetAmount, r.Status.ToString(), r.CurrentStage == null ? null : r.CurrentStage.ToString(),
                r.RejectionReason, r.CancelledReason, r.ResultingContractId, r.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<CompensationChangeRequestDto>(Error.NotFound("CompensationChangeRequest.NotFound", $"Compensation change request '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
