using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Notifications.Commands.MarkMyNotificationsRead;

/// <summary>Marks one of the caller's own notifications read, or all of them when <paramref name="Id"/> is null.</summary>
public sealed record MarkMyNotificationsReadCommand(Guid? Id) : ICommand<Result>, ISelfScopedRequest;
