using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.Auth.DTOs;

namespace GreenLand.Application.Features.Shared.Auth.Commands.Login;

public sealed record LoginCommand(string Username, string Password, string? IpAddress) : ICommand<Result<AuthTokensDto>>;
