using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.BusinessRules.DTOs;

namespace GreenLand.Application.Features.Hr.BusinessRules.Queries.ListBusinessRuleDefinitions;

public sealed record ListBusinessRuleDefinitionsQuery(string? Category, bool? IsActive) : IQuery<Result<List<BusinessRuleDefinitionDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:business-rules:manage";
}
