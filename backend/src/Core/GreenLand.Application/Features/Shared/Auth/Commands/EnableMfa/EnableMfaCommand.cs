using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Shared.Auth.Commands.EnableMfa;

public sealed record EnableMfaCommand(string Code) : ICommand<Result<EnableMfaResultDto>>, ISelfScopedRequest;

public sealed record EnableMfaResultDto(IReadOnlyCollection<string> RecoveryCodes);
