using GreenLand.Application.Common.Messaging;

namespace GreenLand.Application.Features.Shared.Auth.Commands.Logout;

public sealed record LogoutCommand(string RefreshToken) : ICommand, ISelfScopedRequest;
