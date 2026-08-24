using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Oppe.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Oppe.Queries.GetOppeEvaluationById;

public sealed class GetOppeEvaluationByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetOppeEvaluationByIdQuery, Result<OppeEvaluationDto>>
{
    public async Task<Result<OppeEvaluationDto>> Handle(GetOppeEvaluationByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from o in dbContext.OppeEvaluations.AsNoTracking()
            where o.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on o.EmployeeId equals e.Id
            join r in dbContext.Employees.AsNoTracking() on o.ReviewerId equals r.Id into rGroup
            from r in rGroup.DefaultIfEmpty()
            select new OppeEvaluationDto(
                o.Id, o.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, o.PeriodStart, o.PeriodEnd, o.Status.ToString(),
                o.OverallResult == null ? null : o.OverallResult.ToString(), o.ReviewerId, r == null ? null : r.Name.FirstName + " " + r.Name.LastName,
                o.ReviewedAt, o.MetricsSummary, o.Notes, o.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<OppeEvaluationDto>(Error.NotFound("OppeEvaluation.NotFound", $"OPPE evaluation '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
