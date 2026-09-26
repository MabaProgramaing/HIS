using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkAuthorizations.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.WorkAuthorizations.Queries.GetExpiringWorkAuthorizations;

public sealed class GetExpiringWorkAuthorizationsQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetExpiringWorkAuthorizationsQuery, Result<PagedResult<WorkAuthorizationDto>>>
{
    public async Task<Result<PagedResult<WorkAuthorizationDto>>> Handle(GetExpiringWorkAuthorizationsQuery request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);
        var horizon = today.AddDays(request.DaysAhead);

        var query = dbContext.WorkAuthorizations.AsNoTracking()
            .Where(w => w.IsCurrentVersion && w.Status == WorkAuthorizationStatus.Active
                && w.ExpirationDate != null && w.ExpirationDate >= today && w.ExpirationDate <= horizon);

        var joined =
            from w in query
            join e in dbContext.Employees.AsNoTracking() on w.EmployeeId equals e.Id
            orderby w.ExpirationDate, w.Id
            select new { w, e };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new WorkAuthorizationDto(
                x.w.Id, x.w.EmployeeId, x.e.Name.FirstName + " " + x.e.Name.LastName, x.e.EmployeeNumber, x.w.AuthorizationType.ToString(),
                x.w.DocumentNumber, x.w.IssuingAuthority, x.w.SponsorName, x.w.IssueDate, x.w.ExpirationDate, x.w.Status.ToString(),
                x.w.Notes, x.w.Version, x.w.SupersedesWorkAuthorizationId, x.w.IsCurrentVersion, x.w.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<WorkAuthorizationDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
