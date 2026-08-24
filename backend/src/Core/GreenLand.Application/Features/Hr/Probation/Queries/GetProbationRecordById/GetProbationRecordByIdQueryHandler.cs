using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Probation.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Probation.Queries.GetProbationRecordById;

public sealed class GetProbationRecordByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetProbationRecordByIdQuery, Result<ProbationRecordDto>>
{
    public async Task<Result<ProbationRecordDto>> Handle(GetProbationRecordByIdQuery request, CancellationToken cancellationToken)
    {
        var header = await (
            from r in dbContext.ProbationRecords.AsNoTracking()
            where r.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on r.EmployeeId equals e.Id
            select new
            {
                r.Id,
                r.EmployeeId,
                EmployeeName = e.Name.MiddleName == null ? e.Name.FirstName + " " + e.Name.LastName : e.Name.FirstName + " " + e.Name.MiddleName + " " + e.Name.LastName,
                e.EmployeeNumber,
                r.ContractId,
                r.StartDate,
                r.PeriodMonths,
                r.CurrentEndDate,
                r.ExtensionCount,
                r.Status,
                r.CreatedAt
            }).FirstOrDefaultAsync(cancellationToken);

        if (header is null)
            return Result.Failure<ProbationRecordDto>(Error.NotFound("Probation.NotFound", $"Probation record '{request.Id}' was not found."));

        var reviews = await (
            from rv in dbContext.ProbationReviews.AsNoTracking()
            where rv.RecordId == header.Id
            join reviewer in dbContext.Employees.AsNoTracking() on rv.ReviewerId equals reviewer.Id
            orderby rv.ReviewDate
            select new ProbationReviewDto(
                rv.Id, rv.ReviewType.ToString(), rv.ReviewDate, rv.ReviewerId,
                reviewer.Name.MiddleName == null ? reviewer.Name.FirstName + " " + reviewer.Name.LastName : reviewer.Name.FirstName + " " + reviewer.Name.MiddleName + " " + reviewer.Name.LastName,
                rv.Rating, rv.Notes, rv.Outcome == null ? null : rv.Outcome.ToString(), rv.CreatedAt))
            .ToListAsync(cancellationToken);

        var dto = new ProbationRecordDto(
            header.Id, header.EmployeeId, header.EmployeeName, header.EmployeeNumber, header.ContractId, header.StartDate,
            header.PeriodMonths, header.CurrentEndDate, header.ExtensionCount, header.Status.ToString(), header.CreatedAt, reviews);

        return Result.Success(dto);
    }
}
