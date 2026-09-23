using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Shared.Auth.Commands.SetupMfa;

public sealed record SetupMfaCommand : ICommand<Result<SetupMfaResultDto>>, ISelfScopedRequest;

public sealed record SetupMfaResultDto(string Secret, string ProvisioningUri);
