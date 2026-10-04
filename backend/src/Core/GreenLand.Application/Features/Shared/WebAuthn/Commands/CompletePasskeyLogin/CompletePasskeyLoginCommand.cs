using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.Auth.DTOs;

namespace GreenLand.Application.Features.Shared.WebAuthn.Commands.CompletePasskeyLogin;

public sealed record CompletePasskeyLoginCommand(
    string ChallengeToken, string AssertionResponseJson, string? IpAddress, string? UserAgent) : ICommand<Result<AuthTokensDto>>, ISelfScopedRequest;
