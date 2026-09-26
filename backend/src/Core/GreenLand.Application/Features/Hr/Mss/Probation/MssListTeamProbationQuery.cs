using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Probation.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Mss.Probation;

public sealed record MssListTeamProbationQuery(int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<ProbationRecordSummaryDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:mss:access";
}

public sealed class MssListTeamProbationQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<MssListTeamProbationQuery, Result<PagedResult<ProbationRecordSummaryDto>>>
{
    public async Task<Result<PagedResult<ProbationRecordSummaryDto>>> Handle(MssListTeamProbationQuery request, CancellationToken cancellationToken)
    {
        var teamResult = await employeeResolver.ResolveManagerTeamAsync(cancellationToken);

        if (teamResult.IsFailure)
            return Result.Failure<PagedResult<ProbationRecordSummaryDto>>(teamResult.FirstError);

        var teamIds = teamResult.Value.DirectReportEmployeeIds;

        var joined =
            from r in dbContext.ProbationRecords.AsNoTracking()
            where teamIds.Contains(r.EmployeeId)
            join e in dbContext.Employees.AsNoTracking() on r.EmployeeId equals e.Id
            orderby r.CreatedAt descending, r.Id
            select new { r, e };

        var totalCount = await joined.CountAsync(cancellationToken);

        var pageNumber = Math.Max(1, request.PageNumber);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var items = await joined
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new ProbationRecordSummaryDto(
                x.r.Id, x.r.EmployeeId,
                x.e.Name.MiddleName == null ? x.e.Name.FirstName + " " + x.e.Name.LastName : x.e.Name.FirstName + " " + x.e.Name.MiddleName + " " + x.e.Name.LastName,
                x.e.EmployeeNumber, x.r.StartDate, x.r.PeriodMonths, x.r.CurrentEndDate, x.r.ExtensionCount, x.r.Status.ToString(), x.r.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<ProbationRecordSummaryDto>(items, totalCount, pageNumber, pageSize));
    }
}
