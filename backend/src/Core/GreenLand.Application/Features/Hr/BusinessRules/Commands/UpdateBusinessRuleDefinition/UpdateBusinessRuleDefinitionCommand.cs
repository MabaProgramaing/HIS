using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.BusinessRules.Commands.UpdateBusinessRuleDefinition;

/// <summary>Only allowed while the rule is inactive -- an active rule that already fired real decisions is
/// never silently rewritten; deactivate it and edit, or create a new one.</summary>
public sealed record UpdateBusinessRuleDefinitionCommand(
    Guid Id, string Name, string Category, string ConditionJson, string ActionsJson,
    int Priority, DateOnly EffectiveFrom, DateOnly? EffectiveTo) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:business-rules:manage";
}
