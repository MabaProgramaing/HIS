using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Engine;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Notifications.Queries.GetMyNotificationPreferences;

public sealed class GetMyNotificationPreferencesQueryHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser)
    : IRequestHandler<GetMyNotificationPreferencesQuery, Result<IReadOnlyList<WorkflowNotificationPreferenceDto>>>
{
    public async Task<Result<IReadOnlyList<WorkflowNotificationPreferenceDto>>> Handle(
        GetMyNotificationPreferencesQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<IReadOnlyList<WorkflowNotificationPreferenceDto>>(
                Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var stored = await dbContext.WorkflowNotificationPreferences.AsNoTracking()
            .Where(p => p.UserId == currentUser.UserId)
            .ToDictionaryAsync(p => p.Category, p => p.EmailEnabled, cancellationToken);

        var dtos = WorkflowNotificationCategories.All
            .Select(category => new WorkflowNotificationPreferenceDto(
                category,
                category == WorkflowNotificationCategories.Escalation || stored.GetValueOrDefault(category, true),
                Locked: category == WorkflowNotificationCategories.Escalation))
            .ToList();

        return Result.Success<IReadOnlyList<WorkflowNotificationPreferenceDto>>(dtos);
    }
}
