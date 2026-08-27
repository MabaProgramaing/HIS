using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Domain.Entities.Workflow;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Notifications.Commands.SetMyNotificationPreference;

public sealed class SetMyNotificationPreferenceCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser)
    : IRequestHandler<SetMyNotificationPreferenceCommand, Result>
{
    public async Task<Result> Handle(SetMyNotificationPreferenceCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var category = request.Category.Trim().ToLowerInvariant();

        if (!WorkflowNotificationCategories.All.Contains(category))
            return Result.Failure(Error.Validation(
                "WorkflowNotificationPreference.UnknownCategory", $"'{category}' is not a known notification category."));

        // Escalations are operationally mandatory and cannot be muted (spec §35).
        if (category == WorkflowNotificationCategories.Escalation && !request.EmailEnabled)
            return Result.Failure(Error.Conflict(
                "WorkflowNotificationPreference.Locked", "Escalation notifications cannot be disabled."));

        var existing = await dbContext.WorkflowNotificationPreferences
            .FirstOrDefaultAsync(p => p.UserId == currentUser.UserId && p.Category == category, cancellationToken);

        if (existing is null)
        {
            var preference = WorkflowNotificationPreference.Create(currentUser.UserId.Value, category, request.EmailEnabled);
            await unitOfWork.Repository<WorkflowNotificationPreference>().AddAsync(preference, cancellationToken);
        }
        else
        {
            existing.SetEmailEnabled(request.EmailEnabled);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
