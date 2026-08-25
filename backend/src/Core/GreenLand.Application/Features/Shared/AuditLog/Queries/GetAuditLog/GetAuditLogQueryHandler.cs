using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.AuditLog.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Shared.AuditLog.Queries.GetAuditLog;

/// <summary>
/// Cursor-paginated read over AuditLog, following the same Guid.CompareTo descending convention as
/// GetIssuesListQueryHandler -- AuditLog.Id is a version-7 (time-ordered) GUID, so ordering by Id
/// descending is equivalent to ordering by OccurredAtUtc descending without a separate composite
/// cursor, and "AfterId" naturally means "everything older than this row".
/// </summary>
public sealed class GetAuditLogQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetAuditLogQuery, Result<CursorPagedResult<AuditLogDto>>>
{
    public async Task<Result<CursorPagedResult<AuditLogDto>>> Handle(GetAuditLogQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.AuditLogs.AsNoTracking().AsQueryable();

        if (request.FromDate is { } fromDate)
            query = query.Where(l => l.OccurredAtUtc >= fromDate);

        if (request.ToDate is { } toDate)
            query = query.Where(l => l.OccurredAtUtc <= toDate);

        if (request.UserId is { } userId)
            query = query.Where(l => l.UserId == userId);

        if (!string.IsNullOrWhiteSpace(request.EntityName))
            query = query.Where(l => l.EntityName == request.EntityName);

        if (!string.IsNullOrWhiteSpace(request.Action))
            query = query.Where(l => l.Action == request.Action);

        if (request.AfterId is { } afterId)
            query = query.Where(l => l.Id.CompareTo(afterId) < 0);

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var page = await query
            .OrderByDescending(l => l.Id)
            .Take(pageSize + 1)
            .Select(l => new AuditLogDto(
                l.Id, l.OccurredAtUtc, l.UserId, l.UserName, l.Action, l.EntityName, l.EntityId, l.Summary, l.OldValueJson, l.NewValueJson))
            .ToListAsync(cancellationToken);

        var hasMore = page.Count > pageSize;
        var pageItems = hasMore ? page.Take(pageSize).ToList() : page;
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<AuditLogDto>(pageItems, nextCursor));
    }
}
