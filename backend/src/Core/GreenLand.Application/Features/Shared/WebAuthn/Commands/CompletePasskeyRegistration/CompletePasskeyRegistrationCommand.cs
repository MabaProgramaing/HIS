using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Shared.WebAuthn.Commands.CompletePasskeyRegistration;

/// <summary>No IRequirePermission: completes a passkey-registration ceremony for the caller's own account.</summary>
public sealed record CompletePasskeyRegistrationCommand(string AttestationResponseJson, string Nickname) : ICommand<Result>, ISelfScopedRequest;
