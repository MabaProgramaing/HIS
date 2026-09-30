using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Shared.Auth.Commands.DisableMfa;

public sealed record DisableMfaCommand(string CurrentPassword) : ICommand, ISelfScopedRequest;
