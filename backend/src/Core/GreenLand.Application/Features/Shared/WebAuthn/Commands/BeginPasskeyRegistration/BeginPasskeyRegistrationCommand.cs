using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Shared.WebAuthn.Commands.BeginPasskeyRegistration;

/// <summary>No IRequirePermission: starts a passkey-registration ceremony for the caller's own account.</summary>
public sealed record BeginPasskeyRegistrationCommand : ICommand<Result<string>>, ISelfScopedRequest;
