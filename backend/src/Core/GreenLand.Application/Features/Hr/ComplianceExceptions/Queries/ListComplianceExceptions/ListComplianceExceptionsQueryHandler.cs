using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ComplianceExceptions.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.ComplianceExceptions.Queries.ListComplianceExceptions;

public sealed class ListComplianceExceptionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListComplianceExceptionsQuery, Result<PagedResult<ComplianceExceptionDto>>>
{
    public async Task<Result<PagedResult<ComplianceExceptionDto>>> Handle(ListComplianceExceptionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ComplianceExceptions.AsNoTracking();

        if (request.Status is not null)
            query = query.Where(c => c.Status == request.Status);

        var joined =
            from c in query
            join e in dbContext.Employees.AsNoTracking() on c.ApproverEmployeeId equals e.Id
            orderby c.CreatedAt descending, c.Id
            select new { c, e };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new ComplianceExceptionDto(
                x.c.Id,
                x.c.Requirement,
                x.c.Reason,
                x.c.ApproverEmployeeId,
                x.e.Name.FirstName + " " + x.e.Name.LastName,
                x.c.RiskDescription,
                x.c.CompensatingControl,
                x.c.StartDate,
                x.c.ExpirationDate,
                x.c.Status.ToString(),
                x.c.RevocationReason,
                x.c.RevokedAt,
                x.c.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<ComplianceExceptionDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
