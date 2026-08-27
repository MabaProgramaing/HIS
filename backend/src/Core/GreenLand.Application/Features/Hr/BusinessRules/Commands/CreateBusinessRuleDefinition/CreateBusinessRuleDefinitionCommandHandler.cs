using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.BusinessRules.Commands.CreateBusinessRuleDefinition;

public sealed class CreateBusinessRuleDefinitionCommandHandler(IApplicationDbContext dbContext)
    : IRequestHandler<CreateBusinessRuleDefinitionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateBusinessRuleDefinitionCommand request, CancellationToken cancellationToken)
    {
        var rule = BusinessRuleDefinition.Create(
            request.Key, request.Name, request.Category, request.ConditionJson, request.ActionsJson,
            request.Priority, request.EffectiveFrom, request.EffectiveTo);

        dbContext.BusinessRuleDefinitions.Add(rule);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(rule.Id);
    }
}
