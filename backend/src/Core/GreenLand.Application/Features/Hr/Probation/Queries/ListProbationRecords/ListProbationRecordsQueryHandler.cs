using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Probation.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Probation.Queries.ListProbationRecords;

public sealed class ListProbationRecordsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListProbationRecordsQuery, Result<PagedResult<ProbationRecordSummaryDto>>>
{
    public async Task<Result<PagedResult<ProbationRecordSummaryDto>>> Handle(
        ListProbationRecordsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ProbationRecords.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(r => r.EmployeeId == request.EmployeeId);

        if (request.Status is not null)
            query = query.Where(r => r.Status == request.Status);

        if (request.OpenOnly)
        {
            query = query.Where(r =>
                r.Status == ProbationStatus.InProgress || r.Status == ProbationStatus.Extended || r.Status == ProbationStatus.ImprovementPlan);
        }

        var joined =
            from r in query
            join e in dbContext.Employees.AsNoTracking() on r.EmployeeId equals e.Id
            orderby r.CreatedAt descending, r.Id
            select new { r, e };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new ProbationRecordSummaryDto(
                x.r.Id, x.r.EmployeeId,
                x.e.Name.MiddleName == null ? x.e.Name.FirstName + " " + x.e.Name.LastName : x.e.Name.FirstName + " " + x.e.Name.MiddleName + " " + x.e.Name.LastName,
                x.e.EmployeeNumber, x.r.StartDate, x.r.PeriodMonths, x.r.CurrentEndDate, x.r.ExtensionCount, x.r.Status.ToString(), x.r.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<ProbationRecordSummaryDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
