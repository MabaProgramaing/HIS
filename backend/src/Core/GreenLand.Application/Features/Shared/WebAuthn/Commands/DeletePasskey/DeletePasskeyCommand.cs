using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Shared.WebAuthn.Commands.DeletePasskey;

/// <summary>No IRequirePermission: deletes one of the caller's own passkeys, not gated behind an admin permission.</summary>
public sealed record DeletePasskeyCommand(Guid Id) : ICommand<Result>, ISelfScopedRequest;
