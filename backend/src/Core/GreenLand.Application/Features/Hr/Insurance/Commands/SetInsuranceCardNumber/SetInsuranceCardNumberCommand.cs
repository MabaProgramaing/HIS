using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.SetInsuranceCardNumber;

public sealed record SetInsuranceCardNumberCommand(Guid Id, string CardNumber) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:insurance:write";
}
