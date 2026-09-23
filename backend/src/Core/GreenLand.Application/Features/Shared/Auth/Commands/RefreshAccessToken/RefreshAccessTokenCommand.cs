using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.Auth.DTOs;

namespace GreenLand.Application.Features.Shared.Auth.Commands.RefreshAccessToken;

/// <summary>Skips the ambient transaction: reuse detection must revoke the token family even though the refresh itself fails.</summary>
public sealed record RefreshAccessTokenCommand(string RefreshToken, string? IpAddress) : ICommand<Result<AuthTokensDto>>, ISkipTransaction, ISelfScopedRequest;
