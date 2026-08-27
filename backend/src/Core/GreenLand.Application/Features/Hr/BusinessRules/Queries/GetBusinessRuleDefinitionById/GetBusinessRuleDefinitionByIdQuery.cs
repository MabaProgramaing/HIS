using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.BusinessRules.DTOs;

namespace GreenLand.Application.Features.Hr.BusinessRules.Queries.GetBusinessRuleDefinitionById;

public sealed record GetBusinessRuleDefinitionByIdQuery(Guid Id) : IQuery<Result<BusinessRuleDefinitionDto>>, IRequirePermission
{
    public string PermissionCode => "hr:business-rules:manage";
}
