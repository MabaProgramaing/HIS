using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.UpdateInsuranceProvider;

public sealed record UpdateInsuranceProviderCommand(Guid Id, string Name, string? ContactInfo) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:insurance:write";
}
