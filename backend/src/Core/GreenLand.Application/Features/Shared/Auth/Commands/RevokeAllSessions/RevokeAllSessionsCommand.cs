using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Shared.Auth.Commands.RevokeAllSessions;

/// <summary>No IRequirePermission: "sign out everywhere" for the caller's own account, including the session making this call.</summary>
public sealed record RevokeAllSessionsCommand : ICommand<Result>, ISelfScopedRequest;
