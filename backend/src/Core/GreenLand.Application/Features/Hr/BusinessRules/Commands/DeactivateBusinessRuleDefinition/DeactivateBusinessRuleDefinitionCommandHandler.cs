using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.BusinessRules.Commands.DeactivateBusinessRuleDefinition;

public sealed class DeactivateBusinessRuleDefinitionCommandHandler(IApplicationDbContext dbContext)
    : IRequestHandler<DeactivateBusinessRuleDefinitionCommand, Result>
{
    public async Task<Result> Handle(DeactivateBusinessRuleDefinitionCommand request, CancellationToken cancellationToken)
    {
        var rule = await dbContext.BusinessRuleDefinitions.FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (rule is null)
            return Result.Failure(Error.NotFound("BusinessRule.NotFound", $"Business rule '{request.Id}' was not found."));

        if (!rule.IsActive)
            return Result.Failure(Error.Conflict("BusinessRule.AlreadyInactive", "This business rule is already inactive."));

        rule.Deactivate();

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
