using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.BusinessRules.Commands.UpdateBusinessRuleDefinition;

public sealed class UpdateBusinessRuleDefinitionCommandHandler(IApplicationDbContext dbContext)
    : IRequestHandler<UpdateBusinessRuleDefinitionCommand, Result>
{
    public async Task<Result> Handle(UpdateBusinessRuleDefinitionCommand request, CancellationToken cancellationToken)
    {
        var rule = await dbContext.BusinessRuleDefinitions.FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (rule is null)
            return Result.Failure(Error.NotFound("BusinessRule.NotFound", $"Business rule '{request.Id}' was not found."));

        if (rule.IsActive)
            return Result.Failure(Error.Conflict("BusinessRule.Active", "Cannot edit an active business rule. Deactivate it and create a new version instead."));

        rule.Update(request.Name, request.Category, request.ConditionJson, request.ActionsJson, request.Priority, request.EffectiveFrom, request.EffectiveTo);

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
