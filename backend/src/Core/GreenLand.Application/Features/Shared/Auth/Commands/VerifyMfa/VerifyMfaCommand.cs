using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.Auth.DTOs;

namespace GreenLand.Application.Features.Shared.Auth.Commands.VerifyMfa;

public sealed record VerifyMfaCommand(string MfaChallengeToken, string Code, string? IpAddress) : ICommand<Result<AuthTokensDto>>;
