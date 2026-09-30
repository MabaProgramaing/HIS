using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Shared.Auth.Commands.RevokeOtherSessions;

/// <summary>No IRequirePermission: revokes the caller's own other sessions, not gated behind an admin permission.</summary>
public sealed record RevokeOtherSessionsCommand : ICommand<Result>, ISelfScopedRequest;
