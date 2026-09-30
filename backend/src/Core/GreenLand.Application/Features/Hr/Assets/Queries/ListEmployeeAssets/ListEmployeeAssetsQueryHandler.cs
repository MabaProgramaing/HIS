using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Assets.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Assets.Queries.ListEmployeeAssets;

public sealed class ListEmployeeAssetsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListEmployeeAssetsQuery, Result<PagedResult<EmployeeAssetDto>>>
{
    public async Task<Result<PagedResult<EmployeeAssetDto>>> Handle(ListEmployeeAssetsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.EmployeeAssets.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(a => a.EmployeeId == request.EmployeeId);

        if (request.AssetType is not null)
            query = query.Where(a => a.AssetType == request.AssetType);

        if (request.Status is not null)
            query = query.Where(a => a.Status == request.Status);

        var joined =
            from a in query
            join e in dbContext.Employees.AsNoTracking() on a.EmployeeId equals e.Id
            orderby a.CreatedAt descending, a.Id
            select new { a, e };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new EmployeeAssetDto(
                x.a.Id, x.a.EmployeeId, x.e.Name.FirstName + " " + x.e.Name.LastName, x.e.EmployeeNumber,
                x.a.AssetType.ToString(), x.a.AssetName, x.a.SerialNumber, x.a.IssueDate, x.a.Condition.ToString(),
                x.a.ReturnDueDate, x.a.Status.ToString(), x.a.ReturnDate,
                x.a.ReturnCondition == null ? null : x.a.ReturnCondition.ToString(), x.a.Notes, x.a.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<EmployeeAssetDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
