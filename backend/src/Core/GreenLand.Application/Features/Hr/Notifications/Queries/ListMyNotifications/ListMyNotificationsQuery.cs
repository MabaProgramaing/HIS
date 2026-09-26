using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Notifications.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Notifications.Queries.ListMyNotifications;

/// <summary>The self-service notification inbox -- every <see cref="NotificationChannel.InApp"/> row
/// addressed to the caller's own employee record, newest first. Gated by the coarse <c>hr:ess:access</c>
/// permission (every linked employee already holds it) rather than a dedicated notifications permission,
/// since every employee is expected to see their own notifications.</summary>
public sealed record ListMyNotificationsQuery(int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<NotificationInboxDto>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class ListMyNotificationsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<ListMyNotificationsQuery, Result<NotificationInboxDto>>
{
    public async Task<Result<NotificationInboxDto>> Handle(ListMyNotificationsQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<NotificationInboxDto>(employeeResult.FirstError);

        var employeeId = employeeResult.Value.Id;
        var pageNumber = Math.Max(1, request.PageNumber);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var query = dbContext.Notifications.AsNoTracking()
            .Where(n => n.RecipientEmployeeId == employeeId && n.Channel == NotificationChannel.InApp);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(n => n.CreatedAt).ThenBy(n => n.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(n => new NotificationDto(
                n.Id, n.Type.ToString(), n.Subject, n.Body, n.IsRead, n.ReadAt, n.SentAt,
                n.ReferenceEntityType, n.ReferenceEntityId, n.CreatedAt))
            .ToListAsync(cancellationToken);

        var unreadCount = await dbContext.Notifications.AsNoTracking()
            .CountAsync(n => n.RecipientEmployeeId == employeeId && n.Channel == NotificationChannel.InApp && !n.IsRead, cancellationToken);

        return Result.Success(new NotificationInboxDto(new PagedResult<NotificationDto>(items, totalCount, pageNumber, pageSize), unreadCount));
    }
}
