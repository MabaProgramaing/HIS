using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Fppe.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Fppe.Queries.GetFppeEvaluationById;

public sealed class GetFppeEvaluationByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetFppeEvaluationByIdQuery, Result<FppeEvaluationDto>>
{
    public async Task<Result<FppeEvaluationDto>> Handle(GetFppeEvaluationByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from f in dbContext.FppeEvaluations.AsNoTracking()
            where f.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on f.EmployeeId equals e.Id
            join r in dbContext.Employees.AsNoTracking() on f.ReviewerId equals r.Id
            select new FppeEvaluationDto(
                f.Id, f.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, f.Reason.ToString(), f.RelatedPrivilegeRequestId,
                f.PeriodStart, f.PeriodEnd, f.ReviewerId, r.Name.FirstName + " " + r.Name.LastName, f.RequiredCases, f.CasesReviewed,
                f.Results, f.Conditions, f.Status.ToString(), f.FinalDecision.ToString(), f.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<FppeEvaluationDto>(Error.NotFound("FppeEvaluation.NotFound", $"FPPE evaluation '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
