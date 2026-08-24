using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.CreateInsuranceProvider;

public sealed record CreateInsuranceProviderCommand(string Code, string Name, string? ContactInfo) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:insurance:write";
}
