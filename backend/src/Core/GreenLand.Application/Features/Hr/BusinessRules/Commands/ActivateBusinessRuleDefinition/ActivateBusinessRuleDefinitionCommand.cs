using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.BusinessRules.Commands.ActivateBusinessRuleDefinition;

public sealed record ActivateBusinessRuleDefinitionCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:business-rules:manage";
}
