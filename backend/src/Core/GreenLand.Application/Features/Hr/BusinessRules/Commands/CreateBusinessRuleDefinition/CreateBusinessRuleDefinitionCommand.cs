using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.BusinessRules.Commands.CreateBusinessRuleDefinition;

public sealed record CreateBusinessRuleDefinitionCommand(
    string Key, string Name, string Category, string ConditionJson, string ActionsJson,
    int Priority, DateOnly EffectiveFrom, DateOnly? EffectiveTo) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:business-rules:manage";
}
