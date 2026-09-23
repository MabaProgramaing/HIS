using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Shared.Auth.Commands.RevokeSession;

/// <summary>No IRequirePermission: revokes one of the caller's own sessions, not gated behind an admin permission.</summary>
public sealed record RevokeSessionCommand(Guid SessionId) : ICommand<Result>, ISelfScopedRequest;
