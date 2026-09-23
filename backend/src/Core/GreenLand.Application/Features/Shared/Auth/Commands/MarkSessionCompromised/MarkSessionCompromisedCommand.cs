using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Shared.Auth.Commands.MarkSessionCompromised;

/// <summary>No IRequirePermission: "this wasn't me" for one of the caller's own sessions, not gated behind an admin permission.</summary>
public sealed record MarkSessionCompromisedCommand(Guid SessionId) : ICommand<Result>, ISelfScopedRequest;
