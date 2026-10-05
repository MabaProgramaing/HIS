using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Notifications.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Notifications.Queries.ListMyWorkflowNotifications;

public sealed class ListMyWorkflowNotificationsQueryHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser)
    : IRequestHandler<ListMyWorkflowNotificationsQuery, Result<PagedResult<WorkflowNotificationDto>>>
{
    public async Task<Result<PagedResult<WorkflowNotificationDto>>> Handle(
        ListMyWorkflowNotificationsQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<PagedResult<WorkflowNotificationDto>>(
                Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var query = dbContext.WorkflowNotifications.AsNoTracking()
            .Where(n => n.RecipientId == currentUser.UserId);

        if (request.UnreadOnly)
            query = query.Where(n => n.ReadAt == null);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(n => n.Id)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(n => new WorkflowNotificationDto(
                n.Id, n.Title, n.Body, n.Category, n.WorkflowInstanceId, n.TaskId, n.DeepLink, n.CreatedAt, n.ReadAt,
                n.TitleKey, n.BodyKey, n.MessageParams))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<WorkflowNotificationDto>(
            items, totalCount, request.PageNumber, request.PageSize));
    }
}
