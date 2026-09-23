using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Shared.WebAuthn.Commands.BeginPasskeyLogin;

public sealed record BeginPasskeyLoginCommand(string Username) : ICommand<Result<BeginPasskeyLoginResultDto>>, ISelfScopedRequest;

public sealed record BeginPasskeyLoginResultDto(string ChallengeToken, string OptionsJson);
