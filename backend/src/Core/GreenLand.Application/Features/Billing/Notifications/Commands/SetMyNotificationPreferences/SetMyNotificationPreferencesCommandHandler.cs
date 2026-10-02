using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Notifications.Commands.SetMyNotificationPreferences;

public sealed class SetMyNotificationPreferencesCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    : IRequestHandler<SetMyNotificationPreferencesCommand, Result>
{
    public async Task<Result> Handle(SetMyNotificationPreferencesCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Notification.NoUser", "Sign in to set notification preferences."));

        var unknown = request.Preferences.Select(p => p.AlertType).Distinct().Where(t => !NotificationTemplates.AlertTypes.Contains(t)).ToList();

        if (unknown.Count > 0)
            return Result.Failure(Error.Validation("Notification.UnknownAlertType", $"Not a Billing alert type: {string.Join(", ", unknown)}."));

        var existing = await dbContext.BillingNotificationPreferences.Where(p => p.AppUserId == userId).ToListAsync(cancellationToken);

        foreach (var input in request.Preferences)
        {
            var current = existing.FirstOrDefault(p => p.AlertType == input.AlertType && p.Channel == input.Channel);

            if (current is not null)
            {
                current.Set(input.IsEnabled);
                continue;
            }

            // A choice that just restates the default needs no row.
            if (input.IsEnabled == BillingNotificationPreference.DefaultFor(input.Channel))
                continue;

            dbContext.BillingNotificationPreferences.Add(
                BillingNotificationPreference.Create(userId, input.AlertType, input.Channel, input.IsEnabled));
        }

        if (request.Language is not null)
        {
            var profile = await dbContext.BillingNotificationProfiles.FirstOrDefaultAsync(p => p.AppUserId == userId, cancellationToken);

            if (profile is null)
                dbContext.BillingNotificationProfiles.Add(BillingNotificationProfile.Create(userId, request.Language));
            else
                profile.SetLanguage(request.Language);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
