using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.Auth.DTOs;

namespace GreenLand.Application.Features.Shared.Auth.Commands.Login;

/// <summary>Skips the ambient transaction: failed attempts must increment the lockout counter even when the login itself fails.</summary>
public sealed record LoginCommand(string Username, string Password, string? IpAddress, string? UserAgent)
    : ICommand<Result<LoginResultDto>>, ISkipTransaction, ISelfScopedRequest;
